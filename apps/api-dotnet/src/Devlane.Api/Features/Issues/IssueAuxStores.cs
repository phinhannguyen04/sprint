using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Projects;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.Issues;

/// <summary>Port of store.IssueActivityStore. Other features may inject it to log activity rows.</summary>
public sealed class IssueActivityStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, issue_id, project_id, workspace_id, verb, field, old_value, new_value, comment_text, issue_comment_id,
        created_at, updated_at, created_by_id, updated_by_id, actor_id, old_identifier, new_identifier, epoch";

    public async Task CreateAsync(IssueActivity a, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (a.Id == Guid.Empty) a.Id = Guid.NewGuid();
        a.CreatedAt = a.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO issue_activities (id, issue_id, project_id, workspace_id, verb, field, old_value, new_value, comment_text, issue_comment_id,
                created_at, updated_at, created_by_id, actor_id, old_identifier, new_identifier, epoch)
              VALUES (:id, :iid, :pid, :ws, :verb, :field, :ov, :nv, :cm, :icid, :now, :now, :cby, :actor, :oid, :nid, :epoch)",
            new
            {
                id = a.Id.ToString(), iid = a.IssueId?.ToString(), pid = a.ProjectId.ToString(), ws = a.WorkspaceId.ToString(), verb = a.Verb, field = a.Field,
                ov = new ClobParam(a.OldValue), nv = new ClobParam(a.NewValue), cm = new ClobParam(a.CommentText), icid = a.IssueCommentId?.ToString(),
                now = a.CreatedAt, cby = a.CreatedById?.ToString(), actor = a.ActorId?.ToString(), oid = a.OldIdentifier?.ToString(), nid = a.NewIdentifier?.ToString(),
                epoch = a.Epoch,
            });
    }

    public async Task<List<IssueActivity>> ListByIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueActivity>(
            $"SELECT {Cols} FROM issue_activities WHERE issue_id = :id AND deleted_at IS NULL ORDER BY created_at ASC", new { id = issueId.ToString() })).AsList();
    }

    public async Task<List<IssueActivity>> ListByActorAsync(Guid actorId, int limit, CancellationToken ct = default)
    {
        if (limit <= 0) limit = 50;
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueActivity>(
            $"SELECT {Cols} FROM issue_activities WHERE actor_id = :id AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST {limit} ROWS ONLY",
            new { id = actorId.ToString() })).AsList();
    }
}

/// <summary>Port of store.CommentStore.</summary>
public sealed class CommentStore(IDbConnectionFactory db)
{
    private const string Cols = "id, issue_id, project_id, workspace_id, comment_text, comment_access AS \"Access\", created_at, updated_at, created_by_id, updated_by_id";

    public async Task CreateAsync(IssueComment cm, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        cm.CreatedAt = cm.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO issue_comments (id, issue_id, project_id, workspace_id, comment_text, comment_access, created_at, updated_at, created_by_id)
              VALUES (:id, :iid, :pid, :ws, :cm, :p_access, :now, :now, :usr)",
            new
            {
                id = cm.Id.ToString(), iid = cm.IssueId.ToString(), pid = cm.ProjectId.ToString(), ws = cm.WorkspaceId.ToString(), cm = new ClobParam(cm.CommentText),
                p_access = cm.Access, now = cm.CreatedAt, usr = cm.CreatedById?.ToString(),
            });
    }

    public async Task<IssueComment?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IssueComment>($"SELECT {Cols} FROM issue_comments WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    public async Task<List<IssueComment>> ListByIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueComment>(
            $"SELECT {Cols} FROM issue_comments WHERE issue_id = :id AND deleted_at IS NULL ORDER BY created_at ASC", new { id = issueId.ToString() })).AsList();
    }

    public async Task<List<IssueComment>> ListByCreatedByAsync(Guid userId, int limit, CancellationToken ct = default)
    {
        if (limit <= 0) limit = 50;
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueComment>(
            $"SELECT {Cols} FROM issue_comments WHERE created_by_id = :id AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST {limit} ROWS ONLY",
            new { id = userId.ToString() })).AsList();
    }

    public async Task UpdateAsync(IssueComment cm, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        cm.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE issue_comments SET comment_text = :cm, comment_access = :p_access, updated_at = :now WHERE id = :id",
            new { cm = new ClobParam(cm.CommentText), p_access = cm.Access, now = cm.UpdatedAt, id = cm.Id.ToString() });
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issue_comments SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }
}

public sealed class CommentReactionStore(IDbConnectionFactory db)
{
    public async Task<List<Reaction>> ListByCommentAsync(Guid commentId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Reaction>(
            "SELECT id, comment_id AS target_id, reaction AS reaction_name, actor_id, project_id, workspace_id, created_at FROM comment_reactions WHERE comment_id = :id ORDER BY created_at ASC",
            new { id = commentId.ToString() })).AsList();
    }

    public async Task<bool> AddAsync(Reaction r, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        r.CreatedAt = DateTime.UtcNow;
        try
        {
            await c.ExecuteAsync(
                @"INSERT INTO comment_reactions (id, comment_id, reaction, actor_id, project_id, workspace_id, created_at)
                  VALUES (:id, :cid, :re, :actor, :pid, :ws, :now)",
                new { id = r.Id.ToString(), cid = r.TargetId.ToString(), re = r.ReactionName, actor = r.ActorId.ToString(), pid = r.ProjectId.ToString(), ws = r.WorkspaceId.ToString(), now = r.CreatedAt });
            return true;
        }
        catch (OracleException e) when (e.Number == 1) { return false; }
    }

    public async Task RemoveAsync(Guid commentId, Guid actorId, string reaction, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM comment_reactions WHERE comment_id = :cid AND actor_id = :actor AND reaction = :re",
            new { cid = commentId.ToString(), actor = actorId.ToString(), re = reaction });
    }
}

/// <summary>Port of store.IssueSubscriberStore.</summary>
public sealed class IssueSubscriberStore(IDbConnectionFactory db)
{
    /// <summary>Idempotent: re-subscribing is a no-op.</summary>
    public async Task SubscribeAsync(Guid issueId, Guid subscriberId, Guid projectId, Guid workspaceId, CancellationToken ct = default)
    {
        if (issueId == Guid.Empty || subscriberId == Guid.Empty) throw new ArgumentException("subscribe: missing issue or subscriber");
        using var c = await db.OpenAsync(ct);
        try
        {
            await c.ExecuteAsync(
                @"INSERT INTO issue_subscribers (id, issue_id, subscriber_id, project_id, workspace_id, created_at, updated_at)
                  VALUES (:id, :iid, :sid, :pid, :ws, :now, :now)",
                new { id = Guid.NewGuid().ToString(), iid = issueId.ToString(), sid = subscriberId.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now = DateTime.UtcNow });
        }
        catch (OracleException e) when (e.Number == 1) { }
    }

    public async Task UnsubscribeAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM issue_subscribers WHERE issue_id = :iid AND subscriber_id = :sid", new { iid = issueId.ToString(), sid = subscriberId.ToString() });
    }

    public async Task<List<Guid>> ListByIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT subscriber_id FROM issue_subscribers WHERE issue_id = :iid", new { iid = issueId.ToString() })).AsList();
    }

    public async Task<bool> IsSubscribedAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM issue_subscribers WHERE issue_id = :iid AND subscriber_id = :sid",
            new { iid = issueId.ToString(), sid = subscriberId.ToString() }) > 0;
    }
}

/// <summary>file_assets + issue_attachments (the issue-attachment slice of Go's IssueStore).</summary>
public sealed class AttachmentStore(IDbConnectionFactory db)
{
    private const string AssetCols = "id, asset, attributes, asset_size, is_uploaded, issue_id, project_id, workspace_id";

    public async Task CreateAssetAndAttachmentAsync(FileAsset a, string attributesJson, IssueAttachment att, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO file_assets (id, attributes, asset, created_at, updated_at, created_by_id, workspace_id, project_id, issue_id, asset_size, is_uploaded)
              VALUES (:id, :attrs, :asset, :now, :now, :usr, :ws, :pid, :iid, :p_size, 0)",
            new
            {
                id = a.Id.ToString(), attrs = new ClobParam(attributesJson), asset = a.Asset, now, usr = att.CreatedById?.ToString(), ws = a.WorkspaceId?.ToString(),
                pid = a.ProjectId?.ToString(), iid = a.IssueId?.ToString(), p_size = a.AssetSize,
            }, tx);
        att.CreatedAt = att.UpdatedAt = now;
        await c.ExecuteAsync(
            @"INSERT INTO issue_attachments (id, issue_id, asset_id, project_id, workspace_id, created_at, updated_at, created_by_id)
              VALUES (:id, :iid, :aid, :pid, :ws, :now, :now, :usr)",
            new { id = att.Id.ToString(), iid = att.IssueId.ToString(), aid = att.AssetId.ToString(), pid = att.ProjectId.ToString(), ws = att.WorkspaceId.ToString(), now, usr = att.CreatedById?.ToString() }, tx);
        tx.Commit();
    }

    public async Task<FileAsset?> GetAssetAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<FileAsset>($"SELECT {AssetCols} FROM file_assets WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    public async Task MarkUploadedAsync(Guid assetId, string objectPath, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE file_assets SET is_uploaded = 1, asset = :asset, updated_at = :now WHERE id = :id",
            new { asset = objectPath, now = DateTime.UtcNow, id = assetId.ToString() });
    }

    public async Task<(List<IssueAttachment> Attachments, List<FileAsset> Assets)> ListWithAssetsAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var atts = (await c.QueryAsync<IssueAttachment>(
            @"SELECT id, issue_id, asset_id, project_id, workspace_id, created_at, updated_at, created_by_id FROM issue_attachments
              WHERE issue_id = :id AND deleted_at IS NULL ORDER BY created_at ASC", new { id = issueId.ToString() })).AsList();
        if (atts.Count == 0) return (atts, []);
        var assets = (await c.QueryAsync<FileAsset>(
            $"SELECT {AssetCols} FROM file_assets WHERE id IN :ids AND is_uploaded = 1 AND deleted_at IS NULL",
            new { ids = atts.Select(a => a.AssetId.ToString()).Distinct().ToList() })).AsList();
        return (atts, assets);
    }

    public async Task<IssueAttachment?> GetByAssetAsync(Guid assetId, Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IssueAttachment>(
            @"SELECT id, issue_id, asset_id, project_id, workspace_id, created_at, updated_at, created_by_id FROM issue_attachments
              WHERE asset_id = :aid AND issue_id = :iid AND deleted_at IS NULL", new { aid = assetId.ToString(), iid = issueId.ToString() });
    }

    public async Task SoftDeleteAsync(Guid assetId, Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE issue_attachments SET deleted_at = :now WHERE asset_id = :aid AND issue_id = :iid AND deleted_at IS NULL",
            new { now, aid = assetId.ToString(), iid = issueId.ToString() }, tx);
        await c.ExecuteAsync("UPDATE file_assets SET deleted_at = :now WHERE id = :aid AND deleted_at IS NULL", new { now, aid = assetId.ToString() }, tx);
        tx.Commit();
    }
}

/// <summary>Port of store.UserRecentVisitStore.</summary>
public sealed class UserRecentVisitStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, workspace_id, project_id, user_id, entity_identifier, entity_name, last_visited_at, created_at, updated_at, created_by_id, updated_by_id";

    public async Task<List<UserRecentVisit>> ListAsync(Guid workspaceId, Guid userId, int limit, CancellationToken ct = default)
    {
        if (limit <= 0) limit = 20;
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<UserRecentVisit>(
            $@"SELECT {Cols} FROM user_recent_visits WHERE workspace_id = :ws AND user_id = :usr AND deleted_at IS NULL
               ORDER BY last_visited_at DESC FETCH FIRST {limit} ROWS ONLY", new { ws = workspaceId.ToString(), usr = userId.ToString() })).AsList();
    }

    public async Task UpsertAsync(Guid workspaceId, Guid userId, string entityName, Guid? entityId, Guid? projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var now = DateTime.UtcNow;
        var existing = await c.QueryFirstOrDefaultAsync<string>(
            $@"SELECT id FROM user_recent_visits WHERE workspace_id = :ws AND user_id = :usr AND entity_name = :en AND deleted_at IS NULL
               AND {(entityId is null ? "entity_identifier IS NULL" : "entity_identifier = :eid")} FETCH FIRST 1 ROW ONLY",
            new { ws = workspaceId.ToString(), usr = userId.ToString(), en = entityName, eid = entityId?.ToString() });
        if (existing is not null)
        {
            await c.ExecuteAsync("UPDATE user_recent_visits SET last_visited_at = :now, project_id = :pid, updated_at = :now WHERE id = :id",
                new { now, pid = projectId?.ToString(), id = existing });
            return;
        }
        await c.ExecuteAsync(
            @"INSERT INTO user_recent_visits (id, workspace_id, user_id, entity_name, entity_identifier, project_id, last_visited_at, created_at, updated_at)
              VALUES (:id, :ws, :usr, :en, :eid, :pid, :now, :now, :now)",
            new { id = Guid.NewGuid().ToString(), ws = workspaceId.ToString(), usr = userId.ToString(), en = entityName, eid = entityId?.ToString(), pid = projectId?.ToString(), now });
    }
}
