using System.Data;
using Dapper;
using Devlane.Application.EpicsEstimates;
using Devlane.Domain.Common;
using Devlane.Domain.EpicsEstimates;

namespace Devlane.Infrastructure.Persistence.EpicsEstimates;

/// <summary>Direct Dapper access to the issues tables for the epic / intake / poker features.</summary>
public sealed class EpicStore(IDbConnectionFactory db) : IEpicStore
{
    private const string Cols = @"id, name, description, priority, start_date, target_date, sequence_id, project_id, workspace_id, state_id, parent_id,
        created_at, updated_at, created_by_id, updated_by_id, sort_order, archived_at, is_draft, is_epic, description_html, type, estimate_point_id";

    /// <inheritdoc />
    public async Task<IReadOnlyList<EpicIssue>> ListEpicsAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var list = (await c.QueryAsync<EpicIssue>(
            $"SELECT {Cols} FROM issues WHERE project_id = :pid AND is_epic = 1 AND deleted_at IS NULL ORDER BY sort_order ASC, created_at DESC",
            new { pid = projectId.ToString() })).ToList();
        await FillAsync(c, list);
        return list;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EpicIssue>> ListChildrenAsync(Guid epicId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var list = (await c.QueryAsync<EpicIssue>(
            $"SELECT {Cols} FROM issues WHERE parent_id = :eid AND is_epic = 0 AND deleted_at IS NULL ORDER BY sort_order ASC, created_at DESC",
            new { eid = epicId.ToString() })).ToList();
        await FillAsync(c, list);
        return list;
    }

    /// <inheritdoc />
    public async Task<EpicIssue?> GetAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var i = await c.QueryFirstOrDefaultAsync<EpicIssue>($"SELECT {Cols} FROM issues WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
        if (i is not null)
        {
            await FillAsync(c, [i]);
        }
        return i;
    }

    /// <summary>Nạp người nhận và nhãn cho danh sách issue.</summary>
    private static async Task FillAsync(IDbConnection c, IEnumerable<EpicIssue> issues)
    {
        foreach (var i in issues)
        {
            i.AssigneeIds = (await c.QueryAsync<Guid>("SELECT assignee_id FROM issue_assignees WHERE issue_id = :id ORDER BY created_at, id", new { id = i.Id.ToString() })).ToList();
            i.LabelIds = (await c.QueryAsync<Guid>("SELECT label_id FROM issue_labels WHERE issue_id = :id ORDER BY created_at, id", new { id = i.Id.ToString() })).ToList();
        }
    }

    /// <summary>Per-epic child counts by state group (epics without children are absent).</summary>
    public async Task<Dictionary<Guid, Dictionary<string, int>>> ProgressAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<(string Epic, string Grp, int Cnt)>(@"
            SELECT i.parent_id AS epic, COALESCE(st.""group"", 'backlog') AS grp, COUNT(i.id) AS cnt
            FROM issues i
            JOIN issues p ON p.id = i.parent_id AND p.is_epic = 1 AND p.deleted_at IS NULL
            LEFT JOIN states st ON st.id = i.state_id
            WHERE i.project_id = :pid AND i.deleted_at IS NULL AND i.is_epic = 0
            GROUP BY i.parent_id, COALESCE(st.""group"", 'backlog')", new { pid = projectId.ToString() });
        var res = new Dictionary<Guid, Dictionary<string, int>>();
        foreach (var (epic, grp, cnt) in rows)
        {
            var e = Guid.Parse(epic);
            if (!res.TryGetValue(e, out var m))
            {
                res[e] = m = new() { ["backlog"] = 0, ["unstarted"] = 0, ["started"] = 0, ["completed"] = 0, ["cancelled"] = 0 };
            }
            if (m.ContainsKey(grp))
            {
                m[grp] += cnt;
            }
            else
            {
                m["backlog"] += cnt;
            }
        }
        return res;
    }

    /// <inheritdoc />
    public async Task<bool> StateInProjectAsync(Guid stateId, Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM states WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
            new { id = stateId.ToString(), pid = projectId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> LabelInProjectAsync(Guid labelId, Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM labels WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
            new { id = labelId.ToString(), pid = projectId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> IsWorkspaceMemberAsync(Guid workspaceId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM workspace_members WHERE workspace_id = :w AND member_id = :u AND deleted_at IS NULL",
            new { w = workspaceId.ToString(), u = userId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<Guid?> DefaultStateAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var s = await c.QueryFirstOrDefaultAsync<string>(
            @"SELECT id FROM states WHERE project_id = :pid AND ""default"" = 1 AND deleted_at IS NULL ORDER BY sequence ASC, created_at ASC FETCH FIRST 1 ROWS ONLY",
            new { pid = projectId.ToString() });
        return s is null ? null : Guid.Parse(s);
    }

    /// <summary>Thay danh sách người nhận và nhãn của epic.</summary>
    private static async Task ReplaceLinksAsync(IDbConnection c, IDbTransaction tx, EpicIssue e, List<Guid>? assignees, List<Guid>? labels)
    {
        var now = DateTime.UtcNow;
        if (assignees is not null)
        {
            await c.ExecuteAsync("DELETE FROM issue_assignees WHERE issue_id = :id", new { id = e.Id.ToString() }, tx);
            foreach (var a in assignees.Distinct())
            {
                await c.ExecuteAsync(@"INSERT INTO issue_assignees (id, issue_id, assignee_id, project_id, workspace_id, created_at, updated_at)
                    VALUES (:id, :iid, :aid, :pid, :ws, :now, :now)",
                    new { id = Guid.NewGuid().ToString(), iid = e.Id.ToString(), aid = a.ToString(), pid = e.ProjectId.ToString(), ws = e.WorkspaceId.ToString(), now }, tx);
            }
        }
        if (labels is not null)
        {
            await c.ExecuteAsync("DELETE FROM issue_labels WHERE issue_id = :id", new { id = e.Id.ToString() }, tx);
            foreach (var l in labels.Distinct())
            {
                await c.ExecuteAsync(@"INSERT INTO issue_labels (id, issue_id, label_id, project_id, workspace_id, created_at, updated_at)
                    VALUES (:id, :iid, :lid, :pid, :ws, :now, :now)",
                    new { id = Guid.NewGuid().ToString(), iid = e.Id.ToString(), lid = l.ToString(), pid = e.ProjectId.ToString(), ws = e.WorkspaceId.ToString(), now }, tx);
            }
        }
    }

    /// <inheritdoc />
    public async Task<EpicIssue> CreateAsync(EpicIssue e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        // Serialise per-project sequence allocation (Go used an advisory lock).
        await c.ExecuteScalarAsync<string>("SELECT id FROM projects WHERE id = :id FOR UPDATE", new { id = e.ProjectId.ToString() }, tx);
        e.SequenceId = await c.ExecuteScalarAsync<int>("SELECT COALESCE(MAX(sequence_id), 0) FROM issues WHERE project_id = :pid AND deleted_at IS NULL",
            new { pid = e.ProjectId.ToString() }, tx) + 1;
        e.CreatedAt = e.UpdatedAt = DateTime.UtcNow;
        e.Type = "task";
        e.IsEpic = true;
        e.SortOrder = 65535;
        await c.ExecuteAsync(@"INSERT INTO issues (id, name, description_html, priority, sequence_id, project_id, workspace_id, state_id, created_at, updated_at,
                created_by_id, sort_order, is_draft, is_epic, type)
            VALUES (:id, :name, :html, :prio, :seq, :pid, :ws, :sid, :now, :now, :usr, 65535, 0, 1, 'task')",
            new
            {
                id = e.Id.ToString(),
                name = e.Name,
                html = new ClobParam(e.DescriptionHtml),
                prio = string.IsNullOrEmpty(e.Priority) ? null : e.Priority,
                seq = e.SequenceId,
                pid = e.ProjectId.ToString(),
                ws = e.WorkspaceId.ToString(),
                sid = EpicJson.S(e.StateId),
                now = e.CreatedAt,
                usr = EpicJson.S(e.CreatedById),
            }, tx);
        await ReplaceLinksAsync(c, tx, e, e.AssigneeIds, e.LabelIds);
        tx.Commit();
        return e;
    }

    /// <inheritdoc />
    public async Task UpdateAsync(EpicIssue e, Guid userId, string? name, string? priority, string? descriptionHtml, bool descriptionSet, Guid? stateId,
        List<Guid>? assignees, List<Guid>? labels, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var sets = new List<string> { "updated_by_id = :usr", "updated_at = :now" };
        var p = new DynamicParameters();
        p.Add("usr", userId.ToString());
        p.Add("now", DateTime.UtcNow);
        p.Add("id", e.Id.ToString());
        if (name is not null)
        {
            sets.Add("name = :name");
            p.Add("name", name);
        }
        if (priority is not null)
        {
            sets.Add("priority = :prio");
            p.Add("prio", priority);
        }
        if (descriptionSet)
        {
            sets.Add("description_html = :html");
            p.Add("html", new ClobParam(descriptionHtml));
        }
        if (stateId is not null)
        {
            sets.Add("state_id = :sid");
            p.Add("sid", stateId.Value.ToString());
        }
        var n = await c.ExecuteAsync($"UPDATE issues SET {string.Join(", ", sets)} WHERE id = :id AND deleted_at IS NULL", p, tx);
        if (n == 0)
        {
            throw new EeException(404, "Not found");
        }
        await ReplaceLinksAsync(c, tx, e, assignees, labels);
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task SetParentAsync(Guid issueId, Guid? parentId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET parent_id = :par, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { par = EpicJson.S(parentId), now = DateTime.UtcNow, id = issueId.ToString() });
    }

    /// <inheritdoc />
    public async Task SoftDeleteAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task SetEstimatePointAsync(Guid issueId, Guid pointId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET estimate_point_id = :p, updated_by_id = :u, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { p = pointId.ToString(), u = userId.ToString(), now = DateTime.UtcNow, id = issueId.ToString() });
    }
}
