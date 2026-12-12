using Dapper;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Issues;

/// <summary>Port of store.UserRecentVisitStore.</summary>
public sealed class UserRecentVisitStore(IDbConnectionFactory db) : IUserRecentVisitStore
{
    private const string Cols = @"id, workspace_id, project_id, user_id, entity_identifier, entity_name, last_visited_at, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task<List<UserRecentVisit>> ListAsync(Guid workspaceId, Guid userId, int limit, CancellationToken ct = default)
    {
        if (limit <= 0)
        {
            limit = 20;
        }
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<UserRecentVisit>(
            $@"SELECT {Cols} FROM user_recent_visits WHERE workspace_id = :ws AND user_id = :usr AND deleted_at IS NULL
               ORDER BY last_visited_at DESC FETCH FIRST {limit} ROWS ONLY", new { ws = workspaceId.ToString(), usr = userId.ToString() })).AsList();
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task<(Guid WorkspaceId, string Name)?> GetPageAsync(Guid id, CancellationToken ct)
    {
        try
        {
            using var c = await db.OpenAsync(ct);
            var r = await c.QueryFirstOrDefaultAsync<(string Ws, string? Name)?>(
                "SELECT workspace_id AS ws, name FROM pages WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
            return r is null ? null : (Guid.Parse(r.Value.Ws), r.Value.Name ?? "");
        }
        catch (OracleException e) when (e.Number == 942)
        {
            return null;
        }
    }
}
