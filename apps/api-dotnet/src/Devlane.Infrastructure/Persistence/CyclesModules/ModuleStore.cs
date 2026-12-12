using System.Data;
using Dapper;
using Devlane.Application.CyclesModules;
using Devlane.Domain.CyclesModules;

namespace Devlane.Infrastructure.Persistence.CyclesModules;

/// <summary>Port of store.ModuleStore (modules, members, issues, links).</summary>
public sealed class ModuleStore(IDbConnectionFactory db) : IModuleStore
{
    private const string Cols = "id, name, description, start_date, target_date, status, project_id, workspace_id, lead_id, sort_order, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task CreateAsync(Module m, IReadOnlyList<Guid> memberIds, Guid actor, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (m.Id == Guid.Empty)
        {
            m.Id = Guid.NewGuid();
        }
        m.CreatedAt = m.UpdatedAt = DateTime.UtcNow;
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync(
            @"INSERT INTO modules (id, name, description, start_date, target_date, status, project_id, workspace_id, lead_id, sort_order, created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :name, :descr, :sd, :td, :status, :pid, :ws, :lead, :sort, :now, :now, :cb, :ub)",
            new
            {
                id = m.Id.ToString(),
                name = m.Name,
                descr = new ClobParam(m.Description),
                sd = m.StartDate,
                td = m.TargetDate,
                status = m.Status,
                pid = m.ProjectId.ToString(),
                ws = m.WorkspaceId.ToString(),
                lead = m.LeadId?.ToString(),
                sort = m.SortOrder,
                now = m.CreatedAt,
                cb = m.CreatedById?.ToString(),
                ub = m.UpdatedById?.ToString(),
            }, tx);
        if (memberIds.Count > 0)
        {
            await SetMembersAsync(c, tx, m.Id, memberIds, actor);
        }
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task UpdateAsync(Module m, IReadOnlyList<Guid>? memberIds, Guid actor, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        m.UpdatedAt = DateTime.UtcNow;
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync(
            @"UPDATE modules SET name = :name, description = :descr, start_date = :sd, target_date = :td, status = :status, lead_id = :lead, updated_at = :now WHERE id = :id",
            new { name = m.Name, descr = new ClobParam(m.Description), sd = m.StartDate, td = m.TargetDate, status = m.Status, lead = m.LeadId?.ToString(), now = m.UpdatedAt, id = m.Id.ToString() }, tx);
        if (memberIds is not null)
        {
            await SetMembersAsync(c, tx, m.Id, memberIds, actor);
        }
        tx.Commit();
    }

    /// <summary>Thay toàn bộ thành viên của module.</summary>
    private static async Task SetMembersAsync(IDbConnection c, IDbTransaction tx, Guid moduleId, IReadOnlyList<Guid> memberIds, Guid actor)
    {
        await c.ExecuteAsync("DELETE FROM module_members WHERE module_id = :mid", new { mid = moduleId.ToString() }, tx);
        var now = DateTime.UtcNow;
        foreach (var mid in memberIds.Where(x => x != Guid.Empty).Distinct())
        {
            await c.ExecuteAsync(
                @"INSERT INTO module_members (id, module_id, member_id, created_at, updated_at, created_by_id, updated_by_id) VALUES (:id, :mod, :mem, :now, :now, :a, :a)",
                new { id = Guid.NewGuid().ToString(), mod = moduleId.ToString(), mem = mid.ToString(), now, a = actor.ToString() }, tx);
        }
    }

    /// <inheritdoc />
    public async Task<Module?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Module>($"SELECT {Cols} FROM modules WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Module>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Module>($"SELECT {Cols} FROM modules WHERE project_id = :pid AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC",
            new { pid = projectId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE modules SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task AddModuleIssueAsync(Guid moduleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var now = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO module_issues (id, module_id, issue_id, project_id, workspace_id, created_at, updated_at, created_by_id) VALUES (:id, :mid, :iid, :pid, :ws, :now, :now, :cb)",
            new { id = Guid.NewGuid().ToString(), mid = moduleId.ToString(), iid = issueId.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now, cb = by?.ToString() });
    }

    /// <inheritdoc />
    public async Task RemoveModuleIssueAsync(Guid moduleId, Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM module_issues WHERE module_id = :mid AND issue_id = :iid", new { mid = moduleId.ToString(), iid = issueId.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<Guid>> ListModuleIssueIdsAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT issue_id FROM module_issues WHERE module_id = :mid", new { mid = moduleId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<Sql.CountRow>("SELECT module_id AS owner, COUNT(*) AS cnt FROM module_issues WHERE project_id = :pid GROUP BY module_id", new { pid = projectId.ToString() });
        return rows.ToDictionary(r => r.Owner, r => r.Cnt);
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM module_issues WHERE module_id = :mid", new { mid = moduleId.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<Guid>> ListMemberIdsAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT member_id FROM module_members WHERE module_id = :mid ORDER BY created_at, id", new { mid = moduleId.ToString() })).AsList();
    }

    private sealed class MemRow { public Guid Owner { get; set; } public Guid Mem { get; set; } }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, List<Guid>>> MemberIdsByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<MemRow>(
            @"SELECT mm.module_id AS owner, mm.member_id AS mem FROM module_members mm JOIN modules m ON m.id = mm.module_id
              WHERE m.project_id = :pid AND m.deleted_at IS NULL ORDER BY mm.created_at, mm.id", new { pid = projectId.ToString() });
        var d = new Dictionary<Guid, List<Guid>>();
        foreach (var r in rows)
        {
            if (!d.TryGetValue(r.Owner, out var l))
            {
                d[r.Owner] = l = [];
            }
            l.Add(r.Mem);
        }
        return d;
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task<IReadOnlyList<ModuleLink>> ListLinksAsync(Guid moduleId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ModuleLink>($"SELECT {LinkCols} FROM module_links WHERE module_id = :mid ORDER BY created_at DESC", new { mid = moduleId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task CreateLinkAsync(ModuleLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (l.Id == Guid.Empty)
        {
            l.Id = Guid.NewGuid();
        }
        l.CreatedAt = l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO module_links (id, title, url, module_id, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
              VALUES (:id, :title, :url, :mid, :pid, :ws, :now, :now, :cb, :ub)",
            new
            {
                id = l.Id.ToString(),
                title = l.Title,
                url = new ClobParam(l.Url),
                mid = l.ModuleId.ToString(),
                pid = l.ProjectId.ToString(),
                ws = l.WorkspaceId.ToString(),
                now = l.CreatedAt,
                cb = l.CreatedById?.ToString(),
                ub = l.UpdatedById?.ToString(),
            });
    }

    /// <inheritdoc />
    public async Task<ModuleLink?> GetLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ModuleLink>($"SELECT {LinkCols} FROM module_links WHERE id = :id", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task UpdateLinkAsync(ModuleLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE module_links SET title = :title, url = :url, updated_by_id = :ub, updated_at = :now WHERE id = :id",
            new { title = l.Title, url = new ClobParam(l.Url), ub = l.UpdatedById?.ToString(), now = l.UpdatedAt, id = l.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task DeleteLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM module_links WHERE id = :id", new { id = id.ToString() });
    }
}
