using Devlane.Application.Common.Interfaces;
using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Common;
using Devlane.Domain.Issues;
using Devlane.Domain.Projects;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Issues;

/// <summary>
/// Port of service.AttachmentService. Upload uses a presigned PUT (Go used a POST policy): the response's upload_data is
/// {url, fields: {}, method: "PUT", headers: {"Content-Type": ...}}. Also the registered <see cref="IAttachmentDownloadAuthorizer"/>.
/// </summary>
public sealed class AttachmentService(
    IAttachmentStore store, IssueService issueSvc, IIssueStore issues, IObjectStorage storage,
    IWorkspaceStore workspaces, IProjectStore projects, ILogger<AttachmentService> log) : IAttachmentDownloadAuthorizer
{
    /// <summary>Bảo đảm người dùng có quyền với issue thuộc project.</summary>
    private async Task<Issue> EnsureIssueAccessAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await issueSvc.EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var issue = await issues.GetByIdAsync(issueId, ct);
        if (issue is null || issue.ProjectId != projectId)
        {
            throw new IssueException(IssueError.AttachmentNotFound);
        }
        return issue;
    }

    /// <inheritdoc />
    public async Task<bool> AuthorizeDownloadAsync(Guid issueId, Guid assetId, Guid userId, CancellationToken ct)
    {
        var att = await store.GetByAssetAsync(assetId, issueId, ct);
        if (att is null)
        {
            return false;
        }
        var role = await workspaces.GetMemberRoleAsync(att.WorkspaceId, userId, ct);
        if (role is null)
        {
            return false;
        }
        var p = await projects.GetByIdAsync(att.ProjectId, ct);
        if (p is null)
        {
            return false;
        }
        if (p.Network != ProjectNetwork.Public && role < Roles.Admin && await projects.GetMemberAsync(att.ProjectId, userId, ct) is null)
        {
            return false;
        }
        return true;
    }

    /// <summary>Khởi tạo việc tải file đính kèm và trả về URL tải lên có chữ ký.</summary>
    public async Task<Dictionary<string, object?>> InitiateUploadAsync(string slug, Guid projectId, Guid issueId, Guid userId, string name, double size, string contentType, CancellationToken ct)
    {
        if (!storage.Enabled)
        {
            throw new IssueException(IssueError.StorageNotConfigured);
        }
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
                ["id"] = att.Id,
                ["asset_id"] = assetId,
                ["attributes"] = new Dictionary<string, object?> { ["name"] = name, ["size"] = size },
                ["asset_url"] = assetUrl,
                ["issue_id"] = issueId,
                ["updated_at"] = IssueJson.U(att.CreatedAt),
                ["updated_by"] = userId.ToString(),
                ["created_by"] = userId.ToString(),
            },
        };
    }

    /// <summary>Xác nhận file đã được tải lên.</summary>
    public async Task ConfirmUploadAsync(string slug, Guid projectId, Guid issueId, Guid assetId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var asset = await store.GetAssetAsync(assetId, ct);
        if (asset is null || asset.IssueId != issueId)
        {
            throw new IssueException(IssueError.AttachmentNotFound);
        }
        await store.MarkUploadedAsync(assetId, asset.Asset, ct);
        if (await issues.GetByIdAsync(issueId, ct) is { } issue)
        {
            await issueSvc.RecordActivityAsync(issue, userId, "attachment_added", "", asset.Name() ?? "", ct);
        }
    }

    /// <summary>Liệt kê file đính kèm của issue.</summary>
    public async Task<List<Dictionary<string, object?>>> ListAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var (atts, assets) = await store.ListWithAssetsAsync(issueId, ct);
        var map = assets.ToDictionary(a => a.Id);
        var res = new List<Dictionary<string, object?>>();
        foreach (var att in atts)
        {
            if (!map.TryGetValue(att.AssetId, out var asset))
            {
                continue;
            }
            var by = att.CreatedById?.ToString() ?? "";
            res.Add(new()
            {
                ["id"] = att.Id,
                ["asset_id"] = att.AssetId,
                ["attributes"] = new Dictionary<string, object?> { ["name"] = asset.Name(), ["size"] = asset.AssetSize },
                ["asset_url"] = "/api/files/" + asset.Asset,
                ["issue_id"] = issueId,
                ["updated_at"] = IssueJson.U(att.UpdatedAt),
                ["updated_by"] = by,
                ["created_by"] = by,
            });
        }
        return res;
    }

    /// <summary>Xoá một file đính kèm của issue.</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid issueId, Guid assetId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var asset = await store.GetAssetAsync(assetId, ct);
        if (asset is null || asset.IssueId != issueId)
        {
            throw new IssueException(IssueError.AttachmentNotFound);
        }
        await store.SoftDeleteAsync(assetId, issueId, ct);
        if (storage.Enabled && asset.IsUploaded && asset.Asset != "")
        {
            try
            {
                await storage.DeleteAsync(asset.Asset, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("object delete failed: {Error}", ex.Message);
            }
        }
        if (await issues.GetByIdAsync(issueId, ct) is { } issue)
        {
            await issueSvc.RecordActivityAsync(issue, userId, "attachment_removed", asset.Name() ?? "", "", ct);
        }
    }
}
