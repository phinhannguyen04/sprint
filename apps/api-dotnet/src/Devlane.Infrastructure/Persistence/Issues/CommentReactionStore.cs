using Dapper;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Issues;

public sealed class CommentReactionStore(IDbConnectionFactory db) : ICommentReactionStore
{
    /// <inheritdoc />
    public async Task<List<Reaction>> ListByCommentAsync(Guid commentId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Reaction>(
            "SELECT id, comment_id AS target_id, reaction AS reaction_name, actor_id, project_id, workspace_id, created_at FROM comment_reactions WHERE comment_id = :id ORDER BY created_at ASC",
            new { id = commentId.ToString() })).AsList();
    }

    /// <inheritdoc />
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
        catch (OracleException e) when (e.Number == 1)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task RemoveAsync(Guid commentId, Guid actorId, string reaction, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM comment_reactions WHERE comment_id = :cid AND actor_id = :actor AND reaction = :re",
            new { cid = commentId.ToString(), actor = actorId.ToString(), re = reaction });
    }
}
