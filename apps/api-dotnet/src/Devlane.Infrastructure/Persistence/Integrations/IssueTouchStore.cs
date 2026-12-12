using Dapper;
using Devlane.Application.Integrations;

namespace Devlane.Infrastructure.Persistence.Integrations;

/// <summary>The few direct issue/comment queries the GitHub integration needs (the Issues feature owns the real CRUD).</summary>
public sealed class IssueTouchStore(IDbConnectionFactory db) : IIssueTouchStore
{
    /// <inheritdoc />
    public async Task<bool> ExistsInProjectAsync(Guid issueId, Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM issues WHERE id = :p_id AND project_id = :p_proj AND deleted_at IS NULL",
            new { p_id = issueId.ToString(), p_proj = projectId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<IssueHandle?> GetByProjectAndSequenceAsync(Guid projectId, int sequence, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var r = await c.QueryFirstOrDefaultAsync<(string Id, string WorkspaceId)?>(
            "SELECT id, workspace_id FROM issues WHERE project_id = :p_proj AND sequence_id = :p_seq AND deleted_at IS NULL",
            new { p_proj = projectId.ToString(), p_seq = sequence });
        return r is null ? null : new IssueHandle(Guid.Parse(r.Value.Id), projectId, Guid.Parse(r.Value.WorkspaceId));
    }

    /// <inheritdoc />
    public async Task CreateCommentAsync(IssueHandle issue, string html, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO issue_comments (id, issue_id, project_id, workspace_id, comment_text, comment_html)
              VALUES (:p_id, :p_issue, :p_proj, :p_ws, :p_text, :p_html)",
            new
            {
                p_id = Guid.NewGuid().ToString(),
                p_issue = issue.Id.ToString(),
                p_proj = issue.ProjectId.ToString(),
                p_ws = issue.WorkspaceId.ToString(),
                p_text = new ClobParam(html),
                p_html = new ClobParam(html),
            });
    }

    /// <inheritdoc />
    public async Task SetStateAsync(Guid issueId, Guid stateId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET state_id = :p_state, updated_at = :p_now WHERE id = :p_id",
            new { p_state = stateId.ToString(), p_now = DateTime.UtcNow, p_id = issueId.ToString() });
    }
}
