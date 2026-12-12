using Dapper;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;

namespace Devlane.Infrastructure.Persistence.Issues;

/// <summary>Port of store.IssueActivityStore. Other features may inject it to log activity rows.</summary>
public sealed class IssueActivityStore(IDbConnectionFactory db) : IIssueActivityStore
{
    private const string Cols = @"id, issue_id, project_id, workspace_id, verb, field, old_value, new_value, comment_text, issue_comment_id,
        created_at, updated_at, created_by_id, updated_by_id, actor_id, old_identifier, new_identifier, epoch";

    /// <inheritdoc />
    public async Task CreateAsync(IssueActivity a, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (a.Id == Guid.Empty)
        {
            a.Id = Guid.NewGuid();
        }
        a.CreatedAt = a.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO issue_activities (id, issue_id, project_id, workspace_id, verb, field, old_value, new_value, comment_text, issue_comment_id,
                created_at, updated_at, created_by_id, actor_id, old_identifier, new_identifier, epoch)
              VALUES (:id, :iid, :pid, :ws, :verb, :field, :ov, :nv, :cm, :icid, :now, :now, :cby, :actor, :oid, :nid, :epoch)",
            new
            {
                id = a.Id.ToString(),
                iid = a.IssueId?.ToString(),
                pid = a.ProjectId.ToString(),
                ws = a.WorkspaceId.ToString(),
                verb = a.Verb,
                field = a.Field,
                ov = new ClobParam(a.OldValue),
                nv = new ClobParam(a.NewValue),
                cm = new ClobParam(a.CommentText),
                icid = a.IssueCommentId?.ToString(),
                now = a.CreatedAt,
                cby = a.CreatedById?.ToString(),
                actor = a.ActorId?.ToString(),
                oid = a.OldIdentifier?.ToString(),
                nid = a.NewIdentifier?.ToString(),
                epoch = a.Epoch,
            });
    }

    /// <inheritdoc />
    public async Task<List<IssueActivity>> ListByIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueActivity>(
            $"SELECT {Cols} FROM issue_activities WHERE issue_id = :id AND deleted_at IS NULL ORDER BY created_at ASC", new { id = issueId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<IssueActivity>> ListByActorAsync(Guid actorId, int limit, CancellationToken ct = default)
    {
        if (limit <= 0)
        {
            limit = 50;
        }
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueActivity>(
            $"SELECT {Cols} FROM issue_activities WHERE actor_id = :id AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST {limit} ROWS ONLY",
            new { id = actorId.ToString() })).AsList();
    }
}
