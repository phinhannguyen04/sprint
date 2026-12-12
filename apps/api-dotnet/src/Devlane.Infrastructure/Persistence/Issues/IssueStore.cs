using System.Data;
using Dapper;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Issues;

/// <summary>
/// Port of store.IssueStore. Public for other features (cycles, modules, intake, epics, github, export, ...):
/// GetByIdAsync, GetByProjectAndSequenceAsync, ListByIdsAsync, CreateAsync (allocates sequence_id), UpdateFieldsAsync, SoftDeleteAsync,
/// assignee/label/relation helpers, HydrateAsync (fills assignee/label/cycle/module ids).
/// </summary>
public sealed class IssueStore(IDbConnectionFactory db) : IIssueStore
{
    public const string Cols = @"id, name, description_html, priority, start_date, target_date, sequence_id, project_id, workspace_id, state_id, parent_id,
        created_at, updated_at, created_by_id, updated_by_id, sort_order, archived_at, is_draft, is_epic, type, estimate_point_id";

    private const string AliasedCols = @"i.id, i.name, i.description_html, i.priority, i.start_date, i.target_date, i.sequence_id, i.project_id, i.workspace_id,
        i.state_id, i.parent_id, i.created_at, i.updated_at, i.created_by_id, i.updated_by_id, i.sort_order, i.archived_at, i.is_draft, i.is_epic, i.type, i.estimate_point_id";

    /// <summary>Chuyển Guid thành chuỗi để bind tham số.</summary>
    private static string S(Guid g) => g.ToString();
    /// <summary>Kiểm tra lỗi Oracle có phải do bảng không tồn tại (ORA-00942).</summary>
    private static bool NoTable(OracleException e) => e.Number == 942;

    /// <summary>Chia danh sách id thành các lô cho mệnh đề IN.</summary>
    private static IEnumerable<List<string>> Chunks(IEnumerable<Guid> ids, int size = 500)
    {
        var l = new List<string>(size);
        foreach (var id in ids)
        {
            l.Add(id.ToString());
            if (l.Count == size)
            {
                yield return l;
                l = new List<string>(size);
            }
        }
        if (l.Count > 0)
        {
            yield return l;
        }
    }

    /// <summary>Tạo mệnh đề phân trang OFFSET/FETCH.</summary>
    private static string Page(int limit, int offset)
    {
        var s = "";
        if (offset > 0)
        {
            s += $" OFFSET {offset} ROWS";
        }
        if (limit > 0)
        {
            s += offset > 0 ? $" FETCH NEXT {limit} ROWS ONLY" : $" FETCH FIRST {limit} ROWS ONLY";
        }
        return s;
    }

    // ---- reads ----

    /// <inheritdoc />
    public async Task<Issue?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Issue>($"SELECT {Cols} FROM issues WHERE id = :id AND deleted_at IS NULL", new { id = S(id) });
    }

    /// <summary>Resolves a per-project sequence number to an issue ("DEV-42" -> issue).</summary>
    public async Task<Issue?> GetByProjectAndSequenceAsync(Guid projectId, int sequenceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Issue>(
            $"SELECT {Cols} FROM issues WHERE project_id = :pid AND sequence_id = :seq AND deleted_at IS NULL", new { pid = S(projectId), seq = sequenceId });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Issue>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var res = new List<Issue>();
        using var c = await db.OpenAsync(ct);
        foreach (var chunk in Chunks(ids))
        {
            res.AddRange(await c.QueryAsync<Issue>($"SELECT {Cols} FROM issues WHERE id IN :ids AND deleted_at IS NULL", new { ids = chunk }));
        }
        return res;
    }

    /// <inheritdoc />
    public async Task<List<Issue>> ListByProjectAsync(Guid projectId, int limit, int offset, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Issue>(
            $@"SELECT {Cols} FROM issues WHERE project_id = :pid AND deleted_at IS NULL AND archived_at IS NULL AND is_draft = 0
               ORDER BY sort_order ASC, created_at DESC{Page(limit, offset)}", new { pid = S(projectId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<Issue>> ListArchivedByProjectAsync(Guid projectId, int limit, int offset, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Issue>(
            $@"SELECT {Cols} FROM issues WHERE project_id = :pid AND deleted_at IS NULL AND archived_at IS NOT NULL
               ORDER BY archived_at DESC{Page(limit, offset)}", new { pid = S(projectId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<Issue>> ListArchivedByWorkspaceAsync(Guid workspaceId, int limit, int offset, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Issue>(
            $@"SELECT {Cols} FROM issues WHERE workspace_id = :ws AND deleted_at IS NULL AND archived_at IS NOT NULL
               ORDER BY archived_at DESC{Page(limit, offset)}", new { ws = S(workspaceId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<Issue>> ListDraftsByWorkspaceAsync(Guid workspaceId, int limit, int offset, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Issue>(
            $@"SELECT {Cols} FROM issues WHERE workspace_id = :ws AND is_draft = 1 AND deleted_at IS NULL
               ORDER BY updated_at DESC{Page(limit, offset)}", new { ws = S(workspaceId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<Issue>> ListEpicsByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Issue>(
            $"SELECT {Cols} FROM issues WHERE project_id = :pid AND is_epic = 1 AND deleted_at IS NULL ORDER BY sort_order ASC, created_at DESC",
            new { pid = S(projectId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<Issue>> ListIssuesByEpicAsync(Guid epicId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Issue>(
            $"SELECT {Cols} FROM issues WHERE parent_id = :eid AND is_epic = 0 AND deleted_at IS NULL ORDER BY sort_order ASC, created_at DESC",
            new { eid = S(epicId) })).AsList();
    }

    /// <summary>For every epic in the project: child (non-epic) issue counts by state group, keyed by epic id.</summary>
    public async Task<Dictionary<Guid, Dictionary<string, int>>> EpicStateDistributionBulkAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<(string Epic, string Grp, int Cnt)>(
            @"SELECT i.parent_id AS epic, COALESCE(st.""group"", 'backlog') AS grp, COUNT(i.id) AS cnt
              FROM issues i
              JOIN issues p ON p.id = i.parent_id AND p.is_epic = 1 AND p.deleted_at IS NULL
              LEFT JOIN states st ON st.id = i.state_id
              WHERE i.project_id = :pid AND i.deleted_at IS NULL AND i.is_epic = 0
              GROUP BY i.parent_id, COALESCE(st.""group"", 'backlog')", new { pid = S(projectId) });
        var res = new Dictionary<Guid, Dictionary<string, int>>();
        foreach (var r in rows)
        {
            var id = Guid.Parse(r.Epic);
            if (!res.TryGetValue(id, out var m))
            {
                res[id] = m = new Dictionary<string, int> { ["backlog"] = 0, ["unstarted"] = 0, ["started"] = 0, ["completed"] = 0, ["cancelled"] = 0 };
            }
            if (m.ContainsKey(r.Grp))
            {
                m[r.Grp] += r.Cnt;
            }
            else
            {
                m["backlog"] += r.Cnt;
            }
        }
        return res;
    }

    // ---- id lists ----

    /// <inheritdoc />
    public async Task<List<Guid>> ListAssigneesForIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT assignee_id FROM issue_assignees WHERE issue_id = :id", new { id = S(issueId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<List<Guid>> ListLabelsForIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT label_id FROM issue_labels WHERE issue_id = :id", new { id = S(issueId) })).AsList();
    }

    /// <summary>Fills AssigneeIds/LabelIds/CycleIds/ModuleIds for the given issues (cycle/module tables are optional).</summary>
    public async Task HydrateAsync(IReadOnlyCollection<Issue> issues, CancellationToken ct = default)
    {
        if (issues.Count == 0)
        {
            return;
        }
        var byId = issues.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.ToList());
        using var c = await db.OpenAsync(ct);
        foreach (var chunk in Chunks(byId.Keys))
        {
            await Fill(c, "SELECT issue_id, assignee_id AS v FROM issue_assignees WHERE issue_id IN :ids", chunk, byId, (i, v) => (i.AssigneeIds ??= []).Add(v));
            await Fill(c, "SELECT issue_id, label_id AS v FROM issue_labels WHERE issue_id IN :ids", chunk, byId, (i, v) => (i.LabelIds ??= []).Add(v));
            try
            {
                await Fill(c, "SELECT issue_id, cycle_id AS v FROM cycle_issues WHERE issue_id IN :ids AND deleted_at IS NULL", chunk, byId, (i, v) => (i.CycleIds ??= []).Add(v));
            }
            catch (OracleException e) when (NoTable(e)) { }
            try
            {
                await Fill(c, "SELECT issue_id, module_id AS v FROM module_issues WHERE issue_id IN :ids", chunk, byId, (i, v) => (i.ModuleIds ??= []).Add(v));
            }
            catch (OracleException e) when (NoTable(e)) { }
        }
    }

    /// <summary>Nạp dữ liệu liên quan theo id issue và gắn vào từng issue.</summary>
    private static async Task Fill(IDbConnection c, string sql, List<string> ids, Dictionary<Guid, List<Issue>> byId, Action<Issue, Guid> add)
    {
        foreach (var r in await c.QueryAsync<(string IssueId, string V)>(sql, new { ids }))
        {
            if (byId.TryGetValue(Guid.Parse(r.IssueId), out var list))
            {
                foreach (var i in list)
                {
                    add(i, Guid.Parse(r.V));
                }
            }
        }
    }

    // ---- writes ----

    /// <summary>Inserts the issue and allocates the next per-project sequence_id (serialized per project via a row lock).</summary>
    public async Task CreateAsync(Issue i, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        await c.ExecuteScalarAsync<string>("SELECT id FROM projects WHERE id = :pid FOR UPDATE", new { pid = S(i.ProjectId) }, tx);
        var max = await c.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(sequence_id), 0) FROM issues WHERE project_id = :pid AND deleted_at IS NULL", new { pid = S(i.ProjectId) }, tx);
        i.SequenceId = max + 1;
        i.CreatedAt = i.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO issues (id, name, description_html, priority, start_date, target_date, sequence_id, project_id, workspace_id, state_id, parent_id,
                created_at, updated_at, created_by_id, sort_order, is_draft, is_epic, type, estimate_point_id)
              VALUES (:id, :name, :html, :priority, :sd, :td, :seq, :pid, :ws, :state, :parent, :now, :now, :cby, :sort, :draft, :epic, :type, :est)",
            new
            {
                id = S(i.Id),
                name = i.Name,
                html = new ClobParam(i.DescriptionHtml),
                priority = i.Priority,
                sd = i.StartDate,
                td = i.TargetDate,
                seq = i.SequenceId,
                pid = S(i.ProjectId),
                ws = S(i.WorkspaceId),
                state = i.StateId?.ToString(),
                parent = i.ParentId?.ToString(),
                now = i.CreatedAt,
                cby = i.CreatedById?.ToString(),
                sort = i.SortOrder,
                draft = i.IsDraft ? 1 : 0,
                epic = i.IsEpic ? 1 : 0,
                type = i.Type ?? "task",
                est = i.EstimatePointId?.ToString(),
            }, tx);
        tx.Commit();
    }

    private static readonly HashSet<string> UpdatableCols =
    [
        "name", "priority", "description_html", "state_id", "start_date", "target_date", "parent_id", "is_draft", "type", "estimate_point_id",
        "sort_order", "updated_by_id", "archived_at", "is_epic",
    ];

    /// <summary>Chuyển giá trị sang kiểu Oracle bind được.</summary>
    private static object? Norm(string col, object? v) => v switch
    {
        bool b => b ? 1 : 0,
        Guid g => g.ToString(),
        string s when col == "description_html" => new ClobParam(s),
        _ => v,
    };

    /// <summary>Writes only the given columns (plus updated_at). Returns rows affected among live (not deleted) issues.</summary>
    public async Task<int> UpdateFieldsAsync(Guid issueId, Dictionary<string, object?> fields, CancellationToken ct = default)
    {
        if (fields.Count == 0)
        {
            return 1;
        }
        using var c = await db.OpenAsync(ct);
        var (sql, p) = BuildUpdate(fields, "id = :p_id", out _);
        p.Add("p_id", S(issueId));
        return await c.ExecuteAsync(sql, p);
    }

    /// <summary>Dựng mệnh đề SET và tham số cho các cột được phép cập nhật.</summary>
    private static (string Sql, DynamicParameters P) BuildUpdate(Dictionary<string, object?> fields, string where, out List<string> sets)
    {
        var p = new DynamicParameters();
        sets = [];
        var n = 0;
        foreach (var (k, v) in fields)
        {
            if (!UpdatableCols.Contains(k))
            {
                throw new ArgumentException("unsupported column " + k);
            }
            var pn = "p_" + n++;
            sets.Add($"{k} = :{pn}");
            p.Add(pn, Norm(k, v));
        }
        p.Add("p_now", DateTime.UtcNow);
        return ($"UPDATE issues SET {string.Join(", ", sets)}, updated_at = :p_now WHERE {where} AND deleted_at IS NULL", p);
    }

    /// <summary>Updates the given columns for many issues scoped to a project. Returns rows affected.</summary>
    public async Task<int> BulkUpdateFieldsAsync(Guid projectId, IReadOnlyList<Guid> ids, Dictionary<string, object?> updates, CancellationToken ct = default)
    {
        if (ids.Count == 0 || updates.Count == 0)
        {
            return 0;
        }
        using var c = await db.OpenAsync(ct);
        var total = 0;
        foreach (var chunk in Chunks(ids.Distinct()))
        {
            var (sql, p) = BuildUpdate(updates, "project_id = :p_pid AND id IN :p_ids", out _);
            p.Add("p_pid", S(projectId));
            p.Add("p_ids", chunk);
            total += await c.ExecuteAsync(sql, p);
        }
        return total;
    }

    /// <inheritdoc />
    public Task<int> SetArchivedAsync(Guid id, bool archived, CancellationToken ct = default) =>
        UpdateFieldsAsync(id, new() { ["archived_at"] = archived ? DateTime.UtcNow : null }, ct);

    /// <inheritdoc />
    public Task<int> BulkSetArchivedAsync(Guid projectId, IReadOnlyList<Guid> ids, bool archived, CancellationToken ct = default) =>
        BulkUpdateFieldsAsync(projectId, ids, new() { ["archived_at"] = archived ? DateTime.UtcNow : null }, ct);

    /// <summary>Archives settled (completed/cancelled) issues last touched before cutoff (project auto-archive).</summary>
    public async Task<int> ArchiveSettledBeforeAsync(Guid projectId, DateTime cutoff, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteAsync(
            @"UPDATE issues SET archived_at = :now WHERE project_id = :pid AND deleted_at IS NULL AND archived_at IS NULL AND is_draft = 0
              AND updated_at < :cutoff
              AND state_id IN (SELECT id FROM states WHERE project_id = :pid2 AND ""group"" IN ('completed','cancelled'))",
            new { now = DateTime.UtcNow, pid = S(projectId), pid2 = S(projectId), cutoff });
    }

    /// <summary>Moves still-active issues last touched before cutoff into the project's lowest-sequence cancelled state (project auto-close).</summary>
    public async Task<int> CloseInactiveBeforeAsync(Guid projectId, DateTime cutoff, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var closeState = await c.QueryFirstOrDefaultAsync<string>(
            @"SELECT id FROM states WHERE project_id = :pid AND deleted_at IS NULL AND ""group"" = 'cancelled' ORDER BY sequence ASC, created_at ASC FETCH FIRST 1 ROW ONLY",
            new { pid = S(projectId) });
        if (closeState is null)
        {
            return 0;
        }
        return await c.ExecuteAsync(
            @"UPDATE issues SET state_id = :st, updated_at = :now WHERE project_id = :pid AND deleted_at IS NULL AND archived_at IS NULL AND is_draft = 0
              AND updated_at < :cutoff
              AND (state_id IS NULL OR state_id NOT IN (SELECT id FROM states WHERE project_id = :pid2 AND ""group"" IN ('completed','cancelled')))",
            new { st = closeState, now = DateTime.UtcNow, pid = S(projectId), pid2 = S(projectId), cutoff });
    }

    /// <inheritdoc />
    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = S(id) });
    }

    /// <summary>Flips is_epic. Promotion clears parent_id; demotion only matches when no child work items exist. Returns rows affected.</summary>
    public async Task<int> SetIsEpicAsync(Guid id, Guid userId, bool toEpic, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (toEpic)
        {
            return await c.ExecuteAsync(
                "UPDATE issues SET is_epic = 1, parent_id = NULL, updated_by_id = :usr, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
                new { usr = S(userId), now = DateTime.UtcNow, id = S(id) });
        }
        return await c.ExecuteAsync(
            @"UPDATE issues SET is_epic = 0, updated_by_id = :usr, updated_at = :now WHERE id = :id AND deleted_at IS NULL
              AND NOT EXISTS (SELECT 1 FROM issues c WHERE c.parent_id = issues.id AND c.is_epic = 0 AND c.deleted_at IS NULL)",
            new { usr = S(userId), now = DateTime.UtcNow, id = S(id) });
    }

    /// <summary>Renumbers sort_order to match the order of ids (1024, 2048, ...).</summary>
    public async Task ReorderAsync(Guid projectId, IReadOnlyList<Guid> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0)
        {
            return;
        }
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        for (var i = 0; i < ids.Count; i++)
        {
            await c.ExecuteAsync("UPDATE issues SET sort_order = :so, updated_at = :now WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
                new { so = (double)((i + 1) * 1024), now = DateTime.UtcNow, id = S(ids[i]), pid = S(projectId) }, tx);
        }
        tx.Commit();
    }

    /// <summary>Rehomes an issue into another project (fresh sequence id, project-scoped fields/associations reset). Returns the new sequence id.</summary>
    public async Task<int> MoveToProjectAsync(Guid issueId, Guid targetProjectId, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var pid = S(targetProjectId);
        await c.ExecuteScalarAsync<string>("SELECT id FROM projects WHERE id = :pid FOR UPDATE", new { pid }, tx);
        var seq = await c.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(sequence_id), 0) FROM issues WHERE project_id = :pid AND deleted_at IS NULL", new { pid }, tx) + 1;
        var now = DateTime.UtcNow;
        var id = S(issueId);
        var usr = S(userId);
        await c.ExecuteAsync(
            @"UPDATE issues SET project_id = :pid, sequence_id = :seq, state_id = NULL, parent_id = NULL, estimate_point_id = NULL,
                updated_by_id = :usr, updated_at = :now WHERE id = :id", new { pid, seq, usr, now, id }, tx);
        await c.ExecuteAsync("UPDATE issues SET parent_id = NULL, updated_by_id = :usr, updated_at = :now WHERE parent_id = :id", new { usr, now, id }, tx);
        await c.ExecuteAsync("DELETE FROM issue_labels WHERE issue_id = :id", new { id }, tx);
        await TolerantAsync(c, "DELETE FROM cycle_issues WHERE issue_id = :id", new { id }, tx);
        await TolerantAsync(c, "DELETE FROM module_issues WHERE issue_id = :id", new { id }, tx);
        await c.ExecuteAsync("DELETE FROM issue_relations WHERE issue_id = :id OR related_issue_id = :id", new { id }, tx);
        await c.ExecuteAsync("UPDATE issue_links SET project_id = :pid WHERE issue_id = :id", new { pid, id }, tx);
        await c.ExecuteAsync("UPDATE issue_attachments SET project_id = :pid WHERE issue_id = :id", new { pid, id }, tx);
        await TolerantAsync(c, "UPDATE github_issue_syncs SET project_id = :pid WHERE issue_id = :id", new { pid, id }, tx);
        tx.Commit();
        return seq;
    }

    /// <summary>Thực thi lệnh, bỏ qua nếu bảng không tồn tại.</summary>
    private static async Task TolerantAsync(IDbConnection c, string sql, object p, IDbTransaction tx)
    {
        try
        {
            await c.ExecuteAsync(sql, p, tx);
        }
        catch (OracleException e) when (NoTable(e)) { }
    }

    // ---- description versions ----

    /// <inheritdoc />
    public async Task CreateDescriptionVersionAsync(Guid issueId, string? html, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO issue_description_versions (id, issue_id, description_html, created_at, created_by_id, owned_by_id)
              VALUES (:id, :iid, :html, :now, :usr, :usr)",
            new { id = Guid.NewGuid().ToString(), iid = S(issueId), html = new ClobParam(html), now = DateTime.UtcNow, usr = S(userId) });
    }

    /// <inheritdoc />
    public async Task<List<DescriptionVersion>> ListDescriptionVersionsAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<DescriptionVersion>(
            "SELECT id, issue_id, description_html, created_by_id, owned_by_id, created_at FROM issue_description_versions WHERE issue_id = :id ORDER BY created_at DESC",
            new { id = S(issueId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<DescriptionVersion?> GetDescriptionVersionAsync(Guid versionId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<DescriptionVersion>(
            "SELECT id, issue_id, description_html, created_by_id, owned_by_id, created_at FROM issue_description_versions WHERE id = :id", new { id = S(versionId) });
    }

    // ---- assignees / labels ----

    /// <inheritdoc />
    public async Task AddAssigneeAsync(Guid issueId, Guid assigneeId, Guid projectId, Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO issue_assignees (id, issue_id, assignee_id, project_id, workspace_id, created_at, updated_at)
              VALUES (:id, :iid, :aid, :pid, :ws, :now, :now)",
            new { id = Guid.NewGuid().ToString(), iid = S(issueId), aid = S(assigneeId), pid = S(projectId), ws = S(workspaceId), now = DateTime.UtcNow });
    }

    /// <inheritdoc />
    public async Task RemoveAssigneeAsync(Guid issueId, Guid assigneeId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM issue_assignees WHERE issue_id = :iid AND assignee_id = :aid", new { iid = S(issueId), aid = S(assigneeId) });
    }

    /// <summary>Replaces the whole assignee set atomically.</summary>
    public async Task ReplaceAssigneesAsync(Guid issueId, IEnumerable<Guid> assigneeIds, Guid projectId, Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync("DELETE FROM issue_assignees WHERE issue_id = :iid", new { iid = S(issueId) }, tx);
        foreach (var a in assigneeIds.Distinct())
        {
            await c.ExecuteAsync(
                @"INSERT INTO issue_assignees (id, issue_id, assignee_id, project_id, workspace_id, created_at, updated_at)
                  VALUES (:id, :iid, :aid, :pid, :ws, :now, :now)",
                new { id = Guid.NewGuid().ToString(), iid = S(issueId), aid = S(a), pid = S(projectId), ws = S(workspaceId), now = DateTime.UtcNow }, tx);
        }
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task ReplaceLabelsAsync(Guid issueId, IEnumerable<Guid> labelIds, Guid projectId, Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync("DELETE FROM issue_labels WHERE issue_id = :iid", new { iid = S(issueId) }, tx);
        foreach (var l in labelIds)
        {
            await c.ExecuteAsync(
                @"INSERT INTO issue_labels (id, issue_id, label_id, project_id, workspace_id, created_at, updated_at)
                  VALUES (:id, :iid, :lid, :pid, :ws, :now, :now)",
                new { id = Guid.NewGuid().ToString(), iid = S(issueId), lid = S(l), pid = S(projectId), ws = S(workspaceId), now = DateTime.UtcNow }, tx);
        }
        tx.Commit();
    }

    // ---- relations ----

    /// <inheritdoc />
    public async Task<List<IssueRelationRow>> ListRelationsForIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueRelationRow>(
            "SELECT id, issue_id, related_issue_id, relation_type FROM issue_relations WHERE issue_id = :id ORDER BY created_at ASC", new { id = S(issueId) })).AsList();
    }

    /// <inheritdoc />
    public async Task<bool> RelationExistsAsync(Guid issueId, Guid relatedId, string type, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM issue_relations WHERE issue_id = :a AND related_issue_id = :b AND relation_type = :t",
            new { a = S(issueId), b = S(relatedId), t = type }) > 0;
    }

    /// <summary>Inserts the forward and reverse rows atomically.</summary>
    public async Task CreateRelationPairAsync(Guid issueId, Guid projectId, Guid workspaceId, string type,
        Guid relatedId, Guid relatedProjectId, Guid relatedWorkspaceId, string reverseType, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        const string sql = @"INSERT INTO issue_relations (id, issue_id, related_issue_id, relation_type, project_id, workspace_id, created_at, updated_at, created_by_id)
                             VALUES (:id, :a, :b, :t, :pid, :ws, :now, :now, :usr)";
        var now = DateTime.UtcNow;
        await c.ExecuteAsync(sql, new { id = Guid.NewGuid().ToString(), a = S(issueId), b = S(relatedId), t = type, pid = S(projectId), ws = S(workspaceId), now, usr = S(userId) }, tx);
        await c.ExecuteAsync(sql, new { id = Guid.NewGuid().ToString(), a = S(relatedId), b = S(issueId), t = reverseType, pid = S(relatedProjectId), ws = S(relatedWorkspaceId), now, usr = S(userId) }, tx);
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task DeleteRelationAsync(Guid issueId, Guid relatedId, string type, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM issue_relations WHERE issue_id = :a AND related_issue_id = :b AND relation_type = :t",
            new { a = S(issueId), b = S(relatedId), t = type });
    }

    // ---- links ----

    private const string LinkCols = "id, title, url, issue_id, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task<List<IssueLink>> ListLinksAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IssueLink>($"SELECT {LinkCols} FROM issue_links WHERE issue_id = :id ORDER BY created_at ASC", new { id = S(issueId) })).AsList();
    }

    /// <inheritdoc />
    public async Task CreateLinkAsync(IssueLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.CreatedAt = l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO issue_links (id, title, url, issue_id, project_id, workspace_id, created_at, updated_at, created_by_id)
              VALUES (:id, :title, :url, :iid, :pid, :ws, :now, :now, :usr)",
            new { id = S(l.Id), title = l.Title, url = new ClobParam(l.Url), iid = S(l.IssueId), pid = S(l.ProjectId), ws = S(l.WorkspaceId), now = l.CreatedAt, usr = l.CreatedById?.ToString() });
    }

    /// <inheritdoc />
    public async Task<IssueLink?> GetLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IssueLink>($"SELECT {LinkCols} FROM issue_links WHERE id = :id", new { id = S(id) });
    }

    /// <inheritdoc />
    public async Task UpdateLinkAsync(IssueLink l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE issue_links SET title = :title, url = :url, updated_at = :now WHERE id = :id",
            new { title = l.Title, url = new ClobParam(l.Url), now = l.UpdatedAt, id = S(l.Id) });
    }

    /// <inheritdoc />
    public async Task DeleteLinkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM issue_links WHERE id = :id", new { id = S(id) });
    }

    // ---- reactions ----

    /// <inheritdoc />
    public async Task<List<Reaction>> ListReactionsAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Reaction>(
            "SELECT id, issue_id AS target_id, reaction AS reaction_name, actor_id, project_id, workspace_id, created_at FROM issue_reactions WHERE issue_id = :id ORDER BY created_at ASC",
            new { id = S(issueId) })).AsList();
    }

    /// <summary>False when the unique (issue, reaction, actor) constraint rejected the row.</summary>
    public async Task<bool> AddReactionAsync(Reaction r, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        r.CreatedAt = DateTime.UtcNow;
        try
        {
            await c.ExecuteAsync(
                @"INSERT INTO issue_reactions (id, issue_id, reaction, actor_id, project_id, workspace_id, created_at)
                  VALUES (:id, :iid, :re, :actor, :pid, :ws, :now)",
                new { id = S(r.Id), iid = S(r.TargetId), re = r.ReactionName, actor = S(r.ActorId), pid = S(r.ProjectId), ws = S(r.WorkspaceId), now = r.CreatedAt });
            return true;
        }
        catch (OracleException e) when (e.Number == 1)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task RemoveReactionAsync(Guid issueId, Guid actorId, string reaction, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM issue_reactions WHERE issue_id = :iid AND actor_id = :actor AND reaction = :re",
            new { iid = S(issueId), actor = S(actorId), re = reaction });
    }
}
