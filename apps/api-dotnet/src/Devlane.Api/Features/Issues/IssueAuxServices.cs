using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Infra;
using Devlane.Api.Features.Projects;
using Devlane.Api.Stores;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.Issues;

/// <summary>Port of service.CommentService.</summary>
public sealed class CommentService(
    CommentStore comments, CommentReactionStore reactions, IssueService issueSvc, IssueStore issues, IssueSubscriberStore subs,
    IEnumerable<IIssueEvents> events, ILogger<CommentService> log)
{
    private async Task<Issue> IssueInProjectAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await issueSvc.EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var issue = await issues.GetByIdAsync(issueId, ct);
        if (issue is null || issue.ProjectId != projectId) throw new IssueException(IssueError.CommentNotFound);
        return issue;
    }

    public async Task<List<IssueComment>> ListAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueInProjectAsync(slug, projectId, issueId, userId, ct);
        return await comments.ListByIssueAsync(issueId, ct);
    }

    public async Task<IssueComment> CreateAsync(string slug, Guid projectId, Guid issueId, Guid userId, string comment, string access, CancellationToken ct)
    {
        var issue = await IssueInProjectAsync(slug, projectId, issueId, userId, ct);
        if (access != "INTERNAL" && access != "EXTERNAL") access = "INTERNAL";
        var c = new IssueComment
        {
            Id = Guid.NewGuid(), IssueId = issueId, ProjectId = projectId, WorkspaceId = issue.WorkspaceId, CommentText = comment, Access = access, CreatedById = userId,
        };
        await comments.CreateAsync(c, ct);
        var mentioned = Mentions.Parse(comment);
        foreach (var u in new[] { userId }.Concat(mentioned))
        {
            try { await subs.SubscribeAsync(issue.Id, u, issue.ProjectId, issue.WorkspaceId, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning("auto-subscribe failed: {Error}", ex.Message); }
        }
        foreach (var e in events)
        {
            try { await e.IssueCommentedAsync(issue, userId, comment, mentioned, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning("comment hook failed: {Error}", ex.Message); }
        }
        await issueSvc.RecordActivityAsync(issue, userId, "comment_added", "", "", ct);
        return c;
    }

    public async Task<IssueComment> GetAsync(string slug, Guid projectId, Guid commentId, Guid userId, CancellationToken ct)
    {
        await issueSvc.EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var c = await comments.GetByIdAsync(commentId, ct);
        if (c is null || c.ProjectId != projectId) throw new IssueException(IssueError.CommentNotFound);
        return c;
    }

    public async Task<IssueComment> UpdateAsync(string slug, Guid projectId, Guid commentId, Guid userId, string comment, CancellationToken ct)
    {
        var c = await GetAsync(slug, projectId, commentId, userId, ct);
        if (c.CreatedById != userId) throw new IssueException(IssueError.CommentNotFound);
        c.CommentText = comment;
        await comments.UpdateAsync(c, ct);
        if (await issues.GetByIdAsync(c.IssueId, ct) is { } issue) await issueSvc.RecordActivityAsync(issue, userId, "comment_updated", "", "", ct);
        return c;
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid commentId, Guid userId, CancellationToken ct)
    {
        var c = await GetAsync(slug, projectId, commentId, userId, ct);
        if (c.CreatedById != userId) throw new IssueException(IssueError.CommentNotFound);
        await comments.SoftDeleteAsync(commentId, ct);
        if (await issues.GetByIdAsync(c.IssueId, ct) is { } issue) await issueSvc.RecordActivityAsync(issue, userId, "comment_removed", "", "", ct);
    }

    public async Task<List<Reaction>> ListReactionsAsync(string slug, Guid projectId, Guid commentId, Guid userId, CancellationToken ct)
    {
        await GetAsync(slug, projectId, commentId, userId, ct);
        return await reactions.ListByCommentAsync(commentId, ct);
    }

    public async Task<Reaction> AddReactionAsync(string slug, Guid projectId, Guid commentId, Guid userId, string emoji, CancellationToken ct)
    {
        var c = await GetAsync(slug, projectId, commentId, userId, ct);
        var r = new Reaction { Id = Guid.NewGuid(), TargetId = c.Id, ReactionName = emoji, ActorId = userId, ProjectId = c.ProjectId, WorkspaceId = c.WorkspaceId };
        if (!await reactions.AddAsync(r, ct)) throw new IssueException(IssueError.ReactionExists);
        return r;
    }

    public async Task RemoveReactionAsync(string slug, Guid projectId, Guid commentId, Guid userId, string emoji, CancellationToken ct)
    {
        await GetAsync(slug, projectId, commentId, userId, ct);
        await reactions.RemoveAsync(commentId, userId, emoji, ct);
    }
}

/// <summary>
/// Port of service.AttachmentService. Upload uses a presigned PUT (Go used a POST policy): the response's upload_data is
/// {url, fields: {}, method: "PUT", headers: {"Content-Type": ...}}. Also the registered <see cref="IAttachmentDownloadAuthorizer"/>.
/// </summary>
public sealed class AttachmentService(
    AttachmentStore store, IssueService issueSvc, IssueStore issues, IObjectStorage storage,
    WorkspaceStore workspaces, ProjectStore projects, ILogger<AttachmentService> log) : IAttachmentDownloadAuthorizer
{
    private async Task<Issue> EnsureIssueAccessAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await issueSvc.EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var issue = await issues.GetByIdAsync(issueId, ct);
        if (issue is null || issue.ProjectId != projectId) throw new IssueException(IssueError.AttachmentNotFound);
        return issue;
    }

    public async Task<bool> AuthorizeDownloadAsync(Guid issueId, Guid assetId, Guid userId, CancellationToken ct)
    {
        var att = await store.GetByAssetAsync(assetId, issueId, ct);
        if (att is null) return false;
        var role = await workspaces.GetMemberRoleAsync(att.WorkspaceId, userId, ct);
        if (role is null) return false;
        var p = await projects.GetByIdAsync(att.ProjectId, ct);
        if (p is null) return false;
        if (p.Network != Network.Public && role < Devlane.Api.Models.Roles.Admin && await projects.GetMemberAsync(att.ProjectId, userId, ct) is null) return false;
        return true;
    }

    public async Task<Dictionary<string, object?>> InitiateUploadAsync(string slug, Guid projectId, Guid issueId, Guid userId, string name, double size, string contentType, CancellationToken ct)
    {
        if (!storage.Enabled) throw new IssueException(IssueError.StorageNotConfigured);
        var issue = await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var assetId = Guid.NewGuid();
        var objectName = $"attachments/{issueId}/{assetId}";
        var asset = new FileAsset { Id = assetId, Asset = objectName, AssetSize = size, WorkspaceId = issue.WorkspaceId, ProjectId = projectId, IssueId = issueId };
        var att = new IssueAttachment { Id = Guid.NewGuid(), IssueId = issueId, AssetId = assetId, ProjectId = projectId, WorkspaceId = issue.WorkspaceId, CreatedById = userId };
        var attrs = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object?> { ["name"] = name, ["size"] = size });
        await store.CreateAssetAndAttachmentAsync(asset, attrs, att, ct);

        var ctype = string.IsNullOrEmpty(contentType) ? "application/octet-stream" : contentType;
        var url = storage.PresignedPutUrl(objectName, ctype, TimeSpan.FromMinutes(30));
        var assetUrl = "/api/files/" + objectName;
        return new()
        {
            ["asset_id"] = assetId,
            ["asset_url"] = assetUrl,
            ["upload_data"] = new Dictionary<string, object?> { ["url"] = url, ["fields"] = new Dictionary<string, string>(), ["method"] = "PUT", ["headers"] = new Dictionary<string, string> { ["Content-Type"] = ctype } },
            ["attachment"] = new Dictionary<string, object?>
            {
                ["id"] = att.Id, ["asset_id"] = assetId, ["attributes"] = new Dictionary<string, object?> { ["name"] = name, ["size"] = size },
                ["asset_url"] = assetUrl, ["issue_id"] = issueId, ["updated_at"] = IJ.U(att.CreatedAt), ["updated_by"] = userId.ToString(), ["created_by"] = userId.ToString(),
            },
        };
    }

    public async Task ConfirmUploadAsync(string slug, Guid projectId, Guid issueId, Guid assetId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var asset = await store.GetAssetAsync(assetId, ct);
        if (asset is null || asset.IssueId != issueId) throw new IssueException(IssueError.AttachmentNotFound);
        await store.MarkUploadedAsync(assetId, asset.Asset, ct);
        if (await issues.GetByIdAsync(issueId, ct) is { } issue) await issueSvc.RecordActivityAsync(issue, userId, "attachment_added", "", asset.Name() ?? "", ct);
    }

    public async Task<List<Dictionary<string, object?>>> ListAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var (atts, assets) = await store.ListWithAssetsAsync(issueId, ct);
        var map = assets.ToDictionary(a => a.Id);
        var res = new List<Dictionary<string, object?>>();
        foreach (var att in atts)
        {
            if (!map.TryGetValue(att.AssetId, out var asset)) continue;
            var by = att.CreatedById?.ToString() ?? "";
            res.Add(new()
            {
                ["id"] = att.Id, ["asset_id"] = att.AssetId,
                ["attributes"] = new Dictionary<string, object?> { ["name"] = asset.Name(), ["size"] = asset.AssetSize },
                ["asset_url"] = "/api/files/" + asset.Asset, ["issue_id"] = issueId, ["updated_at"] = IJ.U(att.UpdatedAt), ["updated_by"] = by, ["created_by"] = by,
            });
        }
        return res;
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid issueId, Guid assetId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var asset = await store.GetAssetAsync(assetId, ct);
        if (asset is null || asset.IssueId != issueId) throw new IssueException(IssueError.AttachmentNotFound);
        await store.SoftDeleteAsync(assetId, issueId, ct);
        if (storage.Enabled && asset.IsUploaded && asset.Asset != "")
        {
            try { await storage.DeleteAsync(asset.Asset, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning("object delete failed: {Error}", ex.Message); }
        }
        if (await issues.GetByIdAsync(issueId, ct) is { } issue) await issueSvc.RecordActivityAsync(issue, userId, "attachment_removed", asset.Name() ?? "", "", ct);
    }
}

/// <summary>Port of service.SearchService.</summary>
public sealed class SearchService(SearchStore search, WorkspaceStore workspaces)
{
    private const int PerGroupLimit = 25;

    /// <summary>Throws IssueException(Denied) for unknown workspace / non-member (handler answers 403).</summary>
    public async Task<SearchResults> SearchAsync(string slug, string query, Guid? projectId, Guid userId, CancellationToken ct)
    {
        var w = await workspaces.GetBySlugAsync(slug, ct) ?? throw new IssueException(IssueError.Denied);
        var role = await workspaces.GetMemberRoleAsync(w.Id, userId, ct) ?? throw new IssueException(IssueError.Denied);
        var q = query.Trim();
        if (q == "") return new SearchResults();
        return await search.SearchAsync(w.Id, q, projectId, PerGroupLimit, userId, role >= Devlane.Api.Models.Roles.Admin, ct);
    }
}

/// <summary>Port of service.RecentVisitService.</summary>
public sealed class RecentVisitService(UserRecentVisitStore visits, WorkspaceStore workspaces, IssueStore issues, ProjectStore projects, IDbConnectionFactory db)
{
    private async Task<Guid> EnsureWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await workspaces.GetBySlugAsync(slug, ct) ?? throw new IssueException(IssueError.WorkspaceDenied);
        if (await workspaces.GetMemberRoleAsync(w.Id, userId, ct) is null) throw new IssueException(IssueError.WorkspaceDenied);
        return w.Id;
    }

    private async Task<(Guid WorkspaceId, string Name)?> GetPageAsync(Guid id, CancellationToken ct)
    {
        try
        {
            using var c = await db.OpenAsync(ct);
            var r = await c.QueryFirstOrDefaultAsync<(string Ws, string? Name)?>(
                "SELECT workspace_id AS ws, name FROM pages WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
            return r is null ? null : (Guid.Parse(r.Value.Ws), r.Value.Name ?? "");
        }
        catch (OracleException e) when (e.Number == 942) { return null; }
    }

    public async Task<List<Dictionary<string, object?>>> ListWithDetailsAsync(string slug, Guid userId, int limit, CancellationToken ct)
    {
        var wsId = await EnsureWorkspaceAsync(slug, userId, ct);
        var list = await visits.ListAsync(wsId, userId, limit, ct);
        var res = new List<Dictionary<string, object?>>();
        foreach (var v in list)
        {
            string? title = null, ident = null;
            if (v.EntityIdentifier is { } id)
            {
                switch (v.EntityName)
                {
                    case "issue":
                        if (await issues.GetByIdAsync(id, ct) is { } issue && issue.WorkspaceId == v.WorkspaceId)
                        {
                            title = issue.Name;
                            if (await projects.GetByIdAsync(issue.ProjectId, ct) is { } p) ident = $"{p.Identifier}-{issue.SequenceId}";
                        }
                        break;
                    case "project":
                        if (await projects.GetByIdAsync(id, ct) is { } proj && proj.WorkspaceId == v.WorkspaceId)
                        {
                            title = proj.Name;
                            if (!string.IsNullOrEmpty(proj.Identifier)) ident = proj.Identifier;
                        }
                        break;
                    case "page":
                        if (await GetPageAsync(id, ct) is { } pg && pg.WorkspaceId == v.WorkspaceId) title = pg.Name;
                        break;
                }
            }
            res.Add(v.ToJson(title, ident));
        }
        return res;
    }

    public async Task RecordVisitAsync(string slug, Guid userId, string entityName, Guid? entityId, Guid? projectId, CancellationToken ct)
    {
        var wsId = await EnsureWorkspaceAsync(slug, userId, ct);
        if (projectId is { } pid && !await projects.IsInWorkspaceAsync(pid, wsId, ct)) throw new IssueException(IssueError.Denied);
        if (entityId is { } eid)
        {
            switch (entityName)
            {
                case "issue":
                    var issue = await issues.GetByIdAsync(eid, ct);
                    if (issue is null || issue.WorkspaceId != wsId) throw new IssueException(IssueError.IssueNotFound);
                    break;
                case "project":
                    if (!await projects.IsInWorkspaceAsync(eid, wsId, ct)) throw new IssueException(IssueError.Denied);
                    break;
                case "page":
                    var pg = await GetPageAsync(eid, ct);
                    if (pg is null || pg.Value.WorkspaceId != wsId) throw new IssueException(IssueError.PageNotFound);
                    break;
            }
        }
        await visits.UpsertAsync(wsId, userId, entityName, entityId, projectId, ct);
    }
}
