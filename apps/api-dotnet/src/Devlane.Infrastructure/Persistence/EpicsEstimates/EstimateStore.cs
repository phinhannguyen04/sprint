using Dapper;
using Devlane.Application.EpicsEstimates;
using Devlane.Domain.EpicsEstimates;
using Devlane.Infrastructure.Persistence;

namespace Devlane.Infrastructure.Persistence.EpicsEstimates;

public sealed class EstimateStore(IDbConnectionFactory db) : IEstimateStore
{
    private const string ECols = "id, name, description, type, last_used, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";
    private const string PCols = "id, estimate_id, point_key, description, point_value, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task CreateAsync(Estimate e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        e.CreatedAt = e.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"INSERT INTO estimates (id, name, description, type, last_used, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
            VALUES (:id, :name, :descr, :typ, :lu, :pid, :ws, :now, :now, :cby, :uby)",
            new
            {
                id = e.Id.ToString(),
                name = e.Name,
                descr = new ClobParam(e.Description),
                typ = e.Type,
                lu = e.LastUsed ? 1 : 0,
                pid = e.ProjectId.ToString(),
                ws = e.WorkspaceId.ToString(),
                now = e.CreatedAt,
                cby = DbId.Of(e.CreatedById),
                uby = DbId.Of(e.UpdatedById),
            });
    }

    /// <inheritdoc />
    public async Task<Estimate?> GetAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Estimate>($"SELECT {ECols} FROM estimates WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<Estimate>> ListByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Estimate>($"SELECT {ECols} FROM estimates WHERE project_id = :pid AND deleted_at IS NULL ORDER BY created_at ASC", new { pid = projectId.ToString() })).ToList();
    }

    /// <inheritdoc />
    public async Task UpdateAsync(Estimate e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        e.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"UPDATE estimates SET name = :name, description = :descr, type = :typ, last_used = :lu, updated_at = :now, updated_by_id = :uby WHERE id = :id",
            new { name = e.Name, descr = new ClobParam(e.Description), typ = e.Type, lu = e.LastUsed ? 1 : 0, now = e.UpdatedAt, uby = DbId.Of(e.UpdatedById), id = e.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE estimate_points SET deleted_at = :now WHERE estimate_id = :id AND deleted_at IS NULL", new { now, id = id.ToString() }, tx);
        await c.ExecuteAsync("UPDATE estimates SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now, id = id.ToString() }, tx);
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task<List<EstimatePoint>> ListPointsAsync(Guid estimateId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<EstimatePoint>($"SELECT {PCols} FROM estimate_points WHERE estimate_id = :id AND deleted_at IS NULL ORDER BY point_key ASC, created_at ASC",
            new { id = estimateId.ToString() })).ToList();
    }

    /// <inheritdoc />
    public async Task ReplacePointsAsync(Estimate e, IEnumerable<EstimatePointInput> points, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE estimate_points SET deleted_at = :now WHERE estimate_id = :id AND deleted_at IS NULL", new { now, id = e.Id.ToString() }, tx);
        foreach (var p in points)
        {
            await c.ExecuteAsync(@"INSERT INTO estimate_points (id, estimate_id, point_key, description, point_value, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
                VALUES (:id, :eid, :k, :descr, :v, :pid, :ws, :now, :now, :u, :u)",
                new
                {
                    id = Guid.NewGuid().ToString(),
                    eid = e.Id.ToString(),
                    k = p.Key,
                    descr = new ClobParam(p.Description),
                    v = p.Value,
                    pid = e.ProjectId.ToString(),
                    ws = e.WorkspaceId.ToString(),
                    now,
                    u = userId.ToString(),
                }, tx);
        }
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task ClearLastUsedExceptAsync(Guid projectId, Guid keepId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE estimates SET last_used = 0, updated_at = :now WHERE project_id = :pid AND id <> :keep AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, pid = projectId.ToString(), keep = keepId.ToString() });
    }
}
