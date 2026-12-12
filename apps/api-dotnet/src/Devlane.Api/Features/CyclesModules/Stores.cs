using System.Data;
using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Projects;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.CyclesModules;

internal static class Sql
{
    public static readonly string[] Groups = ["backlog", "unstarted", "started", "completed", "cancelled"];
    public static Dictionary<string, int> NewDist() => Groups.ToDictionary(g => g, _ => 0);
    public sealed class DistRow { public Guid Owner { get; set; } public string? Grp { get; set; } public int Cnt { get; set; } }

    public static Dictionary<Guid, Dictionary<string, int>> Fold(IEnumerable<DistRow> rows)
    {
        var out_ = new Dictionary<Guid, Dictionary<string, int>>();
        foreach (var r in rows)
        {
            if (!out_.TryGetValue(r.Owner, out var m)) out_[r.Owner] = m = NewDist();
            if (r.Grp is not null && m.ContainsKey(r.Grp)) m[r.Grp] += r.Cnt; else m["backlog"] += r.Cnt;
        }
        return out_;
    }

    public sealed class CountRow { public Guid Owner { get; set; } public int Cnt { get; set; } }
}

/// <summary>Port of store.CycleStore.</summary>
public sealed class CycleStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, name, description, start_date, end_date, status, project_id, workspace_id, created_at, updated_at, created_by_id,
        owned_by_id, updated_by_id, sort_order, archived_at, timezone, version, progress_snapshot";

    public async Task CreateAsync(Cycle cy, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (cy.Id == Guid.Empty) cy.Id = Guid.NewGuid();
        cy.CreatedAt = cy.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO cycles (id, name, description, start_date, end_date, status, project_id, workspace_id, created_at, updated_at, created_by_id,
                owned_by_id, updated_by_id, sort_order, timezone, version)
              VALUES (:id, :name, :descr, :sd, :ed, :status, :pid, :ws, :now, :now, :cb, :ob, :ub, :sort, :tz, :ver)",
            new
            {
                id = cy.Id.ToString(), name = cy.Name, descr = new ClobParam(cy.Description), sd = cy.StartDate, ed = cy.EndDate, status = cy.Status,
                pid = cy.ProjectId.ToString(), ws = cy.WorkspaceId.ToString(), now = cy.CreatedAt, cb = cy.CreatedById?.ToString(), ob = cy.OwnedById.ToString(),
                ub = cy.UpdatedById?.ToString(), sort = cy.SortOrder, tz = cy.Timezone, ver = cy.Version,
            });
    }

    public async Task<Cycle?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Cycle>($"SELECT {Cols} FROM cycles WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    public async Task<IReadOnlyList<Cycle>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Cycle>($"SELECT {Cols} FROM cycles WHERE project_id = :pid AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC",
            new { pid = projectId.ToString() })).AsList();
    }

    public async Task UpdateAsync(Cycle cy, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        cy.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE cycles SET name = :name, description = :descr, start_date = :sd, end_date = :ed, status = :status, progress_snapshot = :snap,
                updated_at = :now WHERE id = :id",
            new
            {
                name = cy.Name, descr = new ClobParam(cy.Description), sd = cy.StartDate, ed = cy.EndDate, status = cy.Status, snap = new ClobParam(cy.ProgressSnapshot),
                now = cy.UpdatedAt, id = cy.Id.ToString(),
            });
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE cycles SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    public Task AddCycleIssueAsync(Guid cycleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default) =>
        WithConn(async (c, tx) => await UpsertAsync(c, tx, cycleId, issueId, projectId, workspaceId, by), ct);

    private sealed class LinkRow { public Guid Id { get; set; } public DateTime? DeletedAt { get; set; } }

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
            if (e.DeletedAt is null) return;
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

    public async Task RemoveCycleIssueAsync(Guid cycleId, Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE cycle_issues SET deleted_at = :now WHERE cycle_id = :cid AND issue_id = :iid AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, cid = cycleId.ToString(), iid = issueId.ToString() });
    }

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

    public async Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<Sql.CountRow>(
            "SELECT cycle_id AS owner, COUNT(*) AS cnt FROM cycle_issues WHERE project_id = :pid AND deleted_at IS NULL GROUP BY cycle_id", new { pid = projectId.ToString() });
        return rows.ToDictionary(r => r.Owner, r => r.Cnt);
    }

    public async Task<int> CountAsync(Guid cycleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM cycle_issues WHERE cycle_id = :cid AND deleted_at IS NULL", new { cid = cycleId.ToString() });
    }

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
        foreach (var r in rows) m[r.Grp ?? "backlog"] = r.Cnt;
        return m;
    }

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

    public async Task<Guid?> IssueProjectAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Guid?>("SELECT project_id FROM issues WHERE id = :id AND deleted_at IS NULL", new { id = issueId.ToString() });
    }
}

/// <summary>Port of store.ModuleStore (modules, members, issues, links).</summary>
public sealed class ModuleStore(IDbConnectionFactory db)
{
    private const string Cols = "id, name, description, start_date, target_date, status, project_id, workspace_id, lead_id, sort_order, created_at, updated_at, created_by_id, updated_by_id";

    public async Task CreateAsync(Module m, IReadOnlyList<Guid> memberIds, Guid actor, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (m.Id == Guid.Empty) m.Id = Guid.NewGuid();
        m.CreatedAt = m.UpdatedAt = DateTime.UtcNow;
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync(
            @"INSERT INTO modules (id, name, description, start_date, target_date, status, project_id, workspace_id, lead_id, sort_order, created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :name, :descr, :sd, :td, :status, :pid, :ws, :lead, :sort, :now, :now, :cb, :ub)",
            new
            {
                id = m.Id.ToString(), name = m.Name, descr = new ClobParam(m.Description), sd = m.StartDate, td = m.TargetDate, status = m.Status,
                pid = m.ProjectId.ToString(), ws = m.WorkspaceId.ToString(), lead = m.LeadId?.ToString(), sort = m.SortOrder, now = m.CreatedAt,
                cb = m.CreatedById?.ToString(), ub = m.UpdatedById?.ToString(),
            }, tx);
        if (memberIds.Count > 0) await SetMembersAsync(c, tx, m.Id, memberIds, actor);
        tx.Commit();
    }

    public async Task UpdateAsync(Module m, IReadOnlyList<Guid>? memberIds, Guid actor, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        m.UpdatedAt = DateTime.UtcNow;
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync(
            @"UPDATE modules SET name = :name, description = :descr, start_date = :sd, target_date = :td, status = :status, lead_id = :lead, updated_at = :now WHERE id = :id",
            new { name = m.Name, descr = new ClobParam(m.Description), sd = m.StartDate, td = m.TargetDate, status = m.Status, lead = m.LeadId?.ToString(), now = m.UpdatedAt, id = m.Id.ToString() }, tx);
        if (memberIds is not null) await SetMembersAsync(c, tx, m.Id, memberIds, actor);
        tx.Commit();
    }

    private static async Task SetMembersAsync(IDbConnection c, IDbTransaction tx, Guid moduleId, IReadOnlyList<Guid> memberIds, Guid actor)
    {
        await c.ExecuteAsync("DELETE FROM module_members WHERE module_id = :mid", new { mid = moduleId.ToString() }, tx);
        var now = DateTime.UtcNow;
        foreach (var mid in memberIds.Where(x => x != Guid.Empty).Distinct())
            await c.ExecuteAsync(
                @"INSERT INTO module_members (id, module_id, member_id, created_at, updated_at, created_by_id, updated_by_id) VALUES (:id, :mod, :mem, :now, :now, :a, :a)",
                new { id = Guid.NewGuid().ToString(), mod = moduleId.ToString(), mem = mid.ToString(), now, a = actor.ToString() }, tx);
    }

    public async Task<Module?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Module>($"SELECT {Cols} FROM modules WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    public async Task<IReadOnlyList<Module>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Module>($"SELECT {Cols} FROM modules WHERE project_id = :pid AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC",
            new { pid = projectId.ToString() })).AsList();
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE modules SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    public async Task AddModuleIssueAsync(Guid moduleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var now = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO module_issues (id, module_id, issue_id, project_id, workspace_id, created_at, updated_at, created_by_id) VALUES (:id, :mid, :iid, :pid, :ws, :now, :now, :cb)",
            new { id = Guid.NewGuid().ToString(), mid = moduleId.ToString(), iid = issueId.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now, cb = by?.ToString() });
    }

    public async Task RemoveModuleIssueAsync(Guid moduleId, Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM module_issues WHERE module_id = :mid AND issue_id = :iid", new { mid = moduleId.ToString(), iid = issueId.ToString() });
    }

    public async Task<List<Guid>> ListModuleIssueIdsAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT issue_id FROM module_issues WHERE module_id = :mid", new { mid = moduleId.ToString() })).AsList();
    }

    public async Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<Sql.CountRow>("SELECT module_id AS owner, COUNT(*) AS cnt FROM module_issues WHERE project_id = :pid GROUP BY module_id", new { pid = projectId.ToString() });
        return rows.ToDictionary(r => r.Owner, r => r.Cnt);
    }

    public async Task<int> CountAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM module_issues WHERE module_id = :mid", new { mid = moduleId.ToString() });
    }

    public async Task<List<Guid>> ListMemberIdsAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT member_id FROM module_members WHERE module_id = :mid ORDER BY created_at, id", new { mid = moduleId.ToString() })).AsList();
    }

    private sealed class MemRow { public Guid Owner { get; set; } public Guid Mem { get; set; } }

    public async Task<Dictionary<Guid, List<Guid>>> MemberIdsByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<MemRow>(
            @"SELECT mm.module_id AS owner, mm.member_id AS mem FROM module_members mm JOIN modules m ON m.id = mm.module_id
              WHERE m.project_id = :pid AND m.deleted_at IS NULL ORDER BY mm.created_at, mm.id", new { pid = projectId.ToString() });
        var d = new Dictionary<Guid, List<Guid>>();
        foreach (var r in rows) { if (!d.TryGetValue(r.Owner, out var l)) d[r.Owner] = l = []; l.Add(r.Mem); }
        return d;
    }

    public async Task<Dictionary<Guid, Dictionary<string, int>>> DistributionByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return Sql.Fold(await c.QueryAsync<Sql.DistRow>(
            @"SELECT mi.module_id AS owner, COALESCE(st.""group"", 'backlog') AS grp, COUNT(i.id) AS cnt
              FROM module_issues mi JOIN issues i ON i.id = mi.issue_id AND i.deleted_at IS NULL
              LEFT JOIN states st ON st.id = i.state_id
              WHERE mi.project_id = :pid
              GROUP BY mi.module_id, COALESCE(st.""group"", 'backlog')", new { pid = projectId.ToString() }));
    }

    // ---- links ----
    private const string LinkCols = "id, title, url, module_id, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";

    public async Task<IReadOnlyList<ModuleLink>> ListLinksAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ModuleLink>($"SELECT {LinkCols} FROM module_links WHERE module_id = :mid ORDER BY created_at DESC", new { mid = moduleId.ToString() })).AsList();
    }

    public async Task CreateLinkAsync(ModuleLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (l.Id == Guid.Empty) l.Id = Guid.NewGuid();
        l.CreatedAt = l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO module_links (id, title, url, module_id, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :title, :url, :mid, :pid, :ws, :now, :now, :cb, :ub)",
            new
            {
                id = l.Id.ToString(), title = l.Title, url = new ClobParam(l.Url), mid = l.ModuleId.ToString(), pid = l.ProjectId.ToString(), ws = l.WorkspaceId.ToString(),
                now = l.CreatedAt, cb = l.CreatedById?.ToString(), ub = l.UpdatedById?.ToString(),
            });
    }

    public async Task<ModuleLink?> GetLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ModuleLink>($"SELECT {LinkCols} FROM module_links WHERE id = :id", new { id = id.ToString() });
    }

    public async Task UpdateLinkAsync(ModuleLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE module_links SET title = :title, url = :url, updated_by_id = :ub, updated_at = :now WHERE id = :id",
            new { title = l.Title, url = new ClobParam(l.Url), ub = l.UpdatedById?.ToString(), now = l.UpdatedAt, id = l.Id.ToString() });
    }

    public async Task DeleteLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM module_links WHERE id = :id", new { id = id.ToString() });
    }
}
