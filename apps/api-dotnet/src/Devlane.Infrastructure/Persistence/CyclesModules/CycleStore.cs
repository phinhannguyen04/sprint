using System.Data;
using Dapper;
using Devlane.Application.CyclesModules;
using Devlane.Domain.CyclesModules;

namespace Devlane.Infrastructure.Persistence.CyclesModules;

/// <summary>Port of store.CycleStore.</summary>
public sealed class CycleStore(IDbConnectionFactory db) : ICycleStore
{
    private const string Cols = @"id, name, description, start_date, end_date, status, project_id, workspace_id, created_at, updated_at, created_by_id,
        owned_by_id, updated_by_id, sort_order, archived_at, timezone, version, progress_snapshot";

    /// <inheritdoc />
    public async Task CreateAsync(Cycle cy, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (cy.Id == Guid.Empty)
        {
            cy.Id = Guid.NewGuid();
        }
        cy.CreatedAt = cy.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO cycles (id, name, description, start_date, end_date, status, project_id, workspace_id, created_at, updated_at, created_by_id,
                owned_by_id, updated_by_id, sort_order, timezone, version)
              VALUES (:id, :name, :descr, :sd, :ed, :status, :pid, :ws, :now, :now, :cb, :ob, :ub, :sort, :tz, :ver)",
            new
            {
                id = cy.Id.ToString(),
                name = cy.Name,
                descr = new ClobParam(cy.Description),
                sd = cy.StartDate,
                ed = cy.EndDate,
                status = cy.Status,
                pid = cy.ProjectId.ToString(),
                ws = cy.WorkspaceId.ToString(),
                now = cy.CreatedAt,
                cb = cy.CreatedById?.ToString(),
                ob = cy.OwnedById.ToString(),
                ub = cy.UpdatedById?.ToString(),
                sort = cy.SortOrder,
                tz = cy.Timezone,
                ver = cy.Version,
            });
    }

    /// <inheritdoc />
    public async Task<Cycle?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Cycle>($"SELECT {Cols} FROM cycles WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Cycle>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Cycle>($"SELECT {Cols} FROM cycles WHERE project_id = :pid AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC",
            new { pid = projectId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateAsync(Cycle cy, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        cy.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE cycles SET name = :name, description = :descr, start_date = :sd, end_date = :ed, status = :status, progress_snapshot = :snap,
                updated_at = :now WHERE id = :id",
            new
            {
                name = cy.Name,
                descr = new ClobParam(cy.Description),
                sd = cy.StartDate,
                ed = cy.EndDate,
                status = cy.Status,
                snap = new ClobParam(cy.ProgressSnapshot),
                now = cy.UpdatedAt,
                id = cy.Id.ToString(),
            });
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE cycles SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <inheritdoc />
    public Task AddCycleIssueAsync(Guid cycleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default) =>
        WithConn(async (c, tx) => await UpsertAsync(c, tx, cycleId, issueId, projectId, workspaceId, by), ct);

    private sealed class LinkRow { public Guid Id { get; set; } public DateTime? DeletedAt { get; set; } }

    /// <summary>Mở kết nối và chạy một thao tác trên đó.</summary>
    private async Task WithConn(Func<IDbConnection, IDbTransaction?, Task> f, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await f(c, null);
    }

    /// <summary>Adds a link, reviving a soft-deleted row for the same (cycle, issue) to respect the unique constraint.</summary>
    private static async Task UpsertAsync(IDbConnection c, IDbTransaction? tx, Guid cycleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by)
    {
        var ex = await c.QueryFirstOrDefaultAsync<LinkRow>(
            "SELECT id, deleted_at FROM cycle_issues WHERE cycle_id = :cid AND issue_id = :iid",
            new { cid = cycleId.ToString(), iid = issueId.ToString() }, tx);
        var now = DateTime.UtcNow;
        if (ex is { } e)
        {
            if (e.DeletedAt is null)
            {
                return;
            }
            await c.ExecuteAsync(
                "UPDATE cycle_issues SET project_id = :pid, workspace_id = :ws, created_by_id = :cb, deleted_at = NULL, updated_at = :now WHERE id = :id",
                new { pid = projectId.ToString(), ws = workspaceId.ToString(), cb = by?.ToString(), now, id = e.Id.ToString() }, tx);
            return;
        }
        await c.ExecuteAsync(
            @"INSERT INTO cycle_issues (id, cycle_id, issue_id, project_id, workspace_id, created_at, updated_at, created_by_id)
              VALUES (:id, :cid, :iid, :pid, :ws, :now, :now, :cb)",
            new { id = Guid.NewGuid().ToString(), cid = cycleId.ToString(), iid = issueId.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now, cb = by?.ToString() }, tx);
    }

    /// <inheritdoc />
    public async Task RemoveCycleIssueAsync(Guid cycleId, Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE cycle_issues SET deleted_at = :now WHERE cycle_id = :cid AND issue_id = :iid AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, cid = cycleId.ToString(), iid = issueId.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<Guid>> ListCycleIssueIdsAsync(Guid cycleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT issue_id FROM cycle_issues WHERE cycle_id = :cid AND deleted_at IS NULL", new { cid = cycleId.ToString() })).AsList();
    }

    /// <summary>Moves every incomplete issue (backlog/unstarted/started or no state) from the source cycle to the target, atomically.</summary>
    public async Task<int> TransferIncompleteAsync(Guid sourceId, Cycle target, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var ids = (await c.QueryAsync<Guid>(
            @"SELECT ci.issue_id FROM cycle_issues ci
              JOIN issues i ON i.id = ci.issue_id AND i.deleted_at IS NULL
              LEFT JOIN states st ON st.id = i.state_id
              WHERE ci.cycle_id = :cid AND ci.deleted_at IS NULL
                AND COALESCE(st.""group"", 'backlog') IN ('backlog', 'unstarted', 'started')", new { cid = sourceId.ToString() })).AsList();
        using var tx = c.BeginTransaction();
        var moved = 0;
        foreach (var iid in ids)
        {
            await c.ExecuteAsync("UPDATE cycle_issues SET deleted_at = :now WHERE cycle_id = :cid AND issue_id = :iid AND deleted_at IS NULL",
                new { now = DateTime.UtcNow, cid = sourceId.ToString(), iid = iid.ToString() }, tx);
            await UpsertAsync(c, tx, target.Id, iid, target.ProjectId, target.WorkspaceId, userId);
            moved++;
        }
        tx.Commit();
        return moved;
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<Sql.CountRow>(
            "SELECT cycle_id AS owner, COUNT(*) AS cnt FROM cycle_issues WHERE project_id = :pid AND deleted_at IS NULL GROUP BY cycle_id", new { pid = projectId.ToString() });
        return rows.ToDictionary(r => r.Owner, r => r.Cnt);
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(Guid cycleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM cycle_issues WHERE cycle_id = :cid AND deleted_at IS NULL", new { cid = cycleId.ToString() });
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, int>> StateDistributionAsync(Guid cycleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<Sql.DistRow>(
            @"SELECT ci.cycle_id AS owner, COALESCE(st.""group"", 'backlog') AS grp, COUNT(i.id) AS cnt
              FROM cycle_issues ci JOIN issues i ON i.id = ci.issue_id AND i.deleted_at IS NULL
              LEFT JOIN states st ON st.id = i.state_id
              WHERE ci.cycle_id = :cid AND ci.deleted_at IS NULL
              GROUP BY ci.cycle_id, COALESCE(st.""group"", 'backlog')", new { cid = cycleId.ToString() });
        var m = Sql.NewDist();
        foreach (var r in rows)
        {
            m[r.Grp ?? "backlog"] = r.Cnt;
        }
        return m;
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, Dictionary<string, int>>> DistributionByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return Sql.Fold(await c.QueryAsync<Sql.DistRow>(
            @"SELECT ci.cycle_id AS owner, COALESCE(st.""group"", 'backlog') AS grp, COUNT(i.id) AS cnt
              FROM cycle_issues ci JOIN issues i ON i.id = ci.issue_id AND i.deleted_at IS NULL
              LEFT JOIN states st ON st.id = i.state_id
              WHERE ci.project_id = :pid AND ci.deleted_at IS NULL
              GROUP BY ci.cycle_id, COALESCE(st.""group"", 'backlog')", new { pid = projectId.ToString() }));
    }

    private sealed class ChartRow { public string Dt { get; set; } = ""; public int Cnt { get; set; } }

    /// <summary>date -> number of issues in a "completed" state group last updated that day.</summary>
    public async Task<SortedDictionary<string, int>> CompletionChartAsync(Guid cycleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<ChartRow>(
            @"SELECT TO_CHAR(i.updated_at, 'YYYY-MM-DD') AS dt, COUNT(i.id) AS cnt
              FROM cycle_issues ci JOIN issues i ON i.id = ci.issue_id AND i.deleted_at IS NULL
              JOIN states st ON st.id = i.state_id AND st.""group"" = 'completed'
              WHERE ci.cycle_id = :cid AND ci.deleted_at IS NULL
              GROUP BY TO_CHAR(i.updated_at, 'YYYY-MM-DD')", new { cid = cycleId.ToString() });
        return new SortedDictionary<string, int>(rows.ToDictionary(r => r.Dt, r => r.Cnt), StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public async Task<Guid?> IssueProjectAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Guid?>("SELECT project_id FROM issues WHERE id = :id AND deleted_at IS NULL", new { id = issueId.ToString() });
    }
}
