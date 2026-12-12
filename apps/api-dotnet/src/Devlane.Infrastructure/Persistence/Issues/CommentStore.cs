using Dapper;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;

namespace Devlane.Infrastructure.Persistence.Issues;

/// <summary>Truy cập dữ liệu bình luận.</summary>
public sealed class CommentStore(IDbConnectionFactory db) : ICommentStore
{
    private const string Cols = "id, issue_id, project_id, workspace_id, comment_text, comment_access AS \"Access\", created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task CreateAsync(IssueComment cm, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        cm.CreatedAt = cm.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO issue_comments (id, issue_id, project_id, workspace_id, comment_text, comment_access, created_at, updated_at, created_by_id)
              VALUES (:id, :iid, :pid, :ws, :cm, :p_access, :now, :now, :usr)",
            new
            {
                id = cm.Id.ToString(),
                iid = cm.IssueId.ToString(),
                pid = cm.ProjectId.ToString(),
                ws = cm.WorkspaceId.ToString(),
                cm = new ClobParam(cm.CommentText),
                p_access = cm.Access,
                now = cm.CreatedAt,
                usr = cm.CreatedById?.ToString(),
            });
    }

    /// <inheritdoc />
    public async Task<IssueComment?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IssueComment>($"SELECT {Cols} FROM issue_comments WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<IssueComment>> ListByIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueComment>(
            $"SELECT {Cols} FROM issue_comments WHERE issue_id = :id AND deleted_at IS NULL ORDER BY created_at ASC", new { id = issueId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<IssueComment>> ListByCreatedByAsync(Guid userId, int limit, CancellationToken ct = default)
    {
        if (limit <= 0)
        {
            limit = 50;
        }
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueComment>(
            $"SELECT {Cols} FROM issue_comments WHERE created_by_id = :id AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST {limit} ROWS ONLY",
            new { id = userId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateAsync(IssueComment cm, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        cm.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE issue_comments SET comment_text = :cm, comment_access = :p_access, updated_at = :now WHERE id = :id",
            new { cm = new ClobParam(cm.CommentText), p_access = cm.Access, now = cm.UpdatedAt, id = cm.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issue_comments SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }
}
