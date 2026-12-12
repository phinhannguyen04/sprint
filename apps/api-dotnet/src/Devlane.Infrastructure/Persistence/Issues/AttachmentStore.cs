using Dapper;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;

namespace Devlane.Infrastructure.Persistence.Issues;

/// <summary>file_assets + issue_attachments (the issue-attachment slice of Go's IssueStore).</summary>
public sealed class AttachmentStore(IDbConnectionFactory db) : IAttachmentStore
{
    private const string AssetCols = "id, asset, attributes, asset_size, is_uploaded, issue_id, project_id, workspace_id";

    /// <inheritdoc />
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
                id = a.Id.ToString(),
                attrs = new ClobParam(attributesJson),
                asset = a.Asset,
                now,
                usr = att.CreatedById?.ToString(),
                ws = a.WorkspaceId?.ToString(),
                pid = a.ProjectId?.ToString(),
                iid = a.IssueId?.ToString(),
                p_size = a.AssetSize,
            }, tx);
        att.CreatedAt = att.UpdatedAt = now;
        await c.ExecuteAsync(
            @"INSERT INTO issue_attachments (id, issue_id, asset_id, project_id, workspace_id, created_at, updated_at, created_by_id)
              VALUES (:id, :iid, :aid, :pid, :ws, :now, :now, :usr)",
            new { id = att.Id.ToString(), iid = att.IssueId.ToString(), aid = att.AssetId.ToString(), pid = att.ProjectId.ToString(), ws = att.WorkspaceId.ToString(), now, usr = att.CreatedById?.ToString() }, tx);
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task<FileAsset?> GetAssetAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<FileAsset>($"SELECT {AssetCols} FROM file_assets WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task MarkUploadedAsync(Guid assetId, string objectPath, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE file_assets SET is_uploaded = 1, asset = :asset, updated_at = :now WHERE id = :id",
            new { asset = objectPath, now = DateTime.UtcNow, id = assetId.ToString() });
    }

    /// <inheritdoc />
    public async Task<(List<IssueAttachment> Attachments, List<FileAsset> Assets)> ListWithAssetsAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var atts = (await c.QueryAsync<IssueAttachment>(
            @"SELECT id, issue_id, asset_id, project_id, workspace_id, created_at, updated_at, created_by_id FROM issue_attachments
              WHERE issue_id = :id AND deleted_at IS NULL ORDER BY created_at ASC", new { id = issueId.ToString() })).AsList();
        if (atts.Count == 0)
        {
            return (atts, []);
        }
        var assets = (await c.QueryAsync<FileAsset>(
            $"SELECT {AssetCols} FROM file_assets WHERE id IN :ids AND is_uploaded = 1 AND deleted_at IS NULL",
            new { ids = atts.Select(a => a.AssetId.ToString()).Distinct().ToList() })).AsList();
        return (atts, assets);
    }

    /// <inheritdoc />
    public async Task<IssueAttachment?> GetByAssetAsync(Guid assetId, Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IssueAttachment>(
            @"SELECT id, issue_id, asset_id, project_id, workspace_id, created_at, updated_at, created_by_id FROM issue_attachments
              WHERE asset_id = :aid AND issue_id = :iid AND deleted_at IS NULL", new { aid = assetId.ToString(), iid = issueId.ToString() });
    }

    /// <inheritdoc />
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
