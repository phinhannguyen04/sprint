using System.Data;
using System.Text.Json.Nodes;
using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Projects;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.EpicsEstimates;

internal static class Jx
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static DateTime? U(DateTime? d) => d is null ? null : DateTime.SpecifyKind(d.Value, DateTimeKind.Utc);
    public static void Put(Dictionary<string, object?> d, string k, string? v) { if (!string.IsNullOrEmpty(v)) d[k] = v; }
    public static void Put(Dictionary<string, object?> d, string k, Guid? v) { if (v is not null) d[k] = v; }
    public static void Put(Dictionary<string, object?> d, string k, DateTime? v) { if (v is not null) d[k] = U(v.Value); }
    public static string S(Guid g) => g.ToString();
    public static string? S(Guid? g) => g?.ToString();
}

// ===================== Epics (issues with is_epic = 1) =====================

public sealed class EpicIssue
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Priority { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public int SequenceId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? StateId { get; set; }
    public Guid? ParentId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public double SortOrder { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public bool IsDraft { get; set; }
    public bool IsEpic { get; set; }
    public string? DescriptionHtml { get; set; }
    public string? Type { get; set; }
    public Guid? EstimatePointId { get; set; }
    public List<Guid> AssigneeIds { get; set; } = [];
    public List<Guid> LabelIds { get; set; } = [];

    /// <summary>JSON shape of Go's model.Issue (omitempty fields dropped when empty).</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        if (!string.IsNullOrWhiteSpace(Description))
        {
            try { var n = JsonNode.Parse(Description); if (n is JsonObject o && o.Count > 0) d["description"] = n; } catch (Exception) { /* ignore */ }
        }
        Jx.Put(d, "description_html", DescriptionHtml);
        Jx.Put(d, "priority", Priority);
        Jx.Put(d, "start_date", StartDate);
        Jx.Put(d, "target_date", TargetDate);
        d["sequence_id"] = SequenceId;
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        Jx.Put(d, "state_id", StateId);
        Jx.Put(d, "parent_id", ParentId);
        if (AssigneeIds.Count > 0) d["assignee_ids"] = AssigneeIds;
        if (LabelIds.Count > 0) d["label_ids"] = LabelIds;
        d["created_at"] = Jx.U(CreatedAt);
        d["updated_at"] = Jx.U(UpdatedAt);
        Jx.Put(d, "created_by_id", CreatedById);
        Jx.Put(d, "updated_by_id", UpdatedById);
        d["sort_order"] = SortOrder;
        Jx.Put(d, "archived_at", ArchivedAt);
        d["is_draft"] = IsDraft;
        d["is_epic"] = IsEpic;
        Jx.Put(d, "type", Type);
        Jx.Put(d, "estimate_point_id", EstimatePointId);
        return d;
    }
}

/// <summary>Direct Dapper access to the issues tables for the epic / intake / poker features.</summary>
public sealed class EpicStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, name, description, priority, start_date, target_date, sequence_id, project_id, workspace_id, state_id, parent_id,
        created_at, updated_at, created_by_id, updated_by_id, sort_order, archived_at, is_draft, is_epic, description_html, type, estimate_point_id";

    public async Task<IReadOnlyList<EpicIssue>> ListEpicsAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var list = (await c.QueryAsync<EpicIssue>(
            $"SELECT {Cols} FROM issues WHERE project_id = :pid AND is_epic = 1 AND deleted_at IS NULL ORDER BY sort_order ASC, created_at DESC",
            new { pid = projectId.ToString() })).ToList();
        await FillAsync(c, list);
        return list;
    }

    public async Task<IReadOnlyList<EpicIssue>> ListChildrenAsync(Guid epicId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var list = (await c.QueryAsync<EpicIssue>(
            $"SELECT {Cols} FROM issues WHERE parent_id = :eid AND is_epic = 0 AND deleted_at IS NULL ORDER BY sort_order ASC, created_at DESC",
            new { eid = epicId.ToString() })).ToList();
        await FillAsync(c, list);
        return list;
    }

    public async Task<EpicIssue?> GetAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var i = await c.QueryFirstOrDefaultAsync<EpicIssue>($"SELECT {Cols} FROM issues WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
        if (i is not null) await FillAsync(c, [i]);
        return i;
    }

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
                res[e] = m = new() { ["backlog"] = 0, ["unstarted"] = 0, ["started"] = 0, ["completed"] = 0, ["cancelled"] = 0 };
            if (m.ContainsKey(grp)) m[grp] += cnt; else m["backlog"] += cnt;
        }
        return res;
    }

    public async Task<bool> StateInProjectAsync(Guid stateId, Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM states WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
            new { id = stateId.ToString(), pid = projectId.ToString() }) > 0;
    }

    public async Task<bool> LabelInProjectAsync(Guid labelId, Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM labels WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
            new { id = labelId.ToString(), pid = projectId.ToString() }) > 0;
    }

    public async Task<bool> IsWorkspaceMemberAsync(Guid workspaceId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM workspace_members WHERE workspace_id = :w AND member_id = :u AND deleted_at IS NULL",
            new { w = workspaceId.ToString(), u = userId.ToString() }) > 0;
    }

    public async Task<Guid?> DefaultStateAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var s = await c.QueryFirstOrDefaultAsync<string>(
            @"SELECT id FROM states WHERE project_id = :pid AND ""default"" = 1 AND deleted_at IS NULL ORDER BY sequence ASC, created_at ASC FETCH FIRST 1 ROWS ONLY",
            new { pid = projectId.ToString() });
        return s is null ? null : Guid.Parse(s);
    }

    private static async Task ReplaceLinksAsync(IDbConnection c, IDbTransaction tx, EpicIssue e, List<Guid>? assignees, List<Guid>? labels)
    {
        var now = DateTime.UtcNow;
        if (assignees is not null)
        {
            await c.ExecuteAsync("DELETE FROM issue_assignees WHERE issue_id = :id", new { id = e.Id.ToString() }, tx);
            foreach (var a in assignees.Distinct())
                await c.ExecuteAsync(@"INSERT INTO issue_assignees (id, issue_id, assignee_id, project_id, workspace_id, created_at, updated_at)
                    VALUES (:id, :iid, :aid, :pid, :ws, :now, :now)",
                    new { id = Guid.NewGuid().ToString(), iid = e.Id.ToString(), aid = a.ToString(), pid = e.ProjectId.ToString(), ws = e.WorkspaceId.ToString(), now }, tx);
        }
        if (labels is not null)
        {
            await c.ExecuteAsync("DELETE FROM issue_labels WHERE issue_id = :id", new { id = e.Id.ToString() }, tx);
            foreach (var l in labels.Distinct())
                await c.ExecuteAsync(@"INSERT INTO issue_labels (id, issue_id, label_id, project_id, workspace_id, created_at, updated_at)
                    VALUES (:id, :iid, :lid, :pid, :ws, :now, :now)",
                    new { id = Guid.NewGuid().ToString(), iid = e.Id.ToString(), lid = l.ToString(), pid = e.ProjectId.ToString(), ws = e.WorkspaceId.ToString(), now }, tx);
        }
    }

    public async Task<EpicIssue> CreateAsync(EpicIssue e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        // Serialise per-project sequence allocation (Go used an advisory lock).
        await c.ExecuteScalarAsync<string>("SELECT id FROM projects WHERE id = :id FOR UPDATE", new { id = e.ProjectId.ToString() }, tx);
        e.SequenceId = await c.ExecuteScalarAsync<int>("SELECT COALESCE(MAX(sequence_id), 0) FROM issues WHERE project_id = :pid AND deleted_at IS NULL",
            new { pid = e.ProjectId.ToString() }, tx) + 1;
        e.CreatedAt = e.UpdatedAt = DateTime.UtcNow;
        e.Type = "task"; e.IsEpic = true; e.SortOrder = 65535;
        await c.ExecuteAsync(@"INSERT INTO issues (id, name, description_html, priority, sequence_id, project_id, workspace_id, state_id, created_at, updated_at,
                created_by_id, sort_order, is_draft, is_epic, type)
            VALUES (:id, :name, :html, :prio, :seq, :pid, :ws, :sid, :now, :now, :usr, 65535, 0, 1, 'task')",
            new
            {
                id = e.Id.ToString(), name = e.Name, html = new ClobParam(e.DescriptionHtml), prio = string.IsNullOrEmpty(e.Priority) ? null : e.Priority,
                seq = e.SequenceId, pid = e.ProjectId.ToString(), ws = e.WorkspaceId.ToString(), sid = Jx.S(e.StateId), now = e.CreatedAt, usr = Jx.S(e.CreatedById),
            }, tx);
        await ReplaceLinksAsync(c, tx, e, e.AssigneeIds, e.LabelIds);
        tx.Commit();
        return e;
    }

    public async Task UpdateAsync(EpicIssue e, Guid userId, string? name, string? priority, string? descriptionHtml, bool descriptionSet, Guid? stateId,
        List<Guid>? assignees, List<Guid>? labels, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var sets = new List<string> { "updated_by_id = :usr", "updated_at = :now" };
        var p = new DynamicParameters();
        p.Add("usr", userId.ToString()); p.Add("now", DateTime.UtcNow); p.Add("id", e.Id.ToString());
        if (name is not null) { sets.Add("name = :name"); p.Add("name", name); }
        if (priority is not null) { sets.Add("priority = :prio"); p.Add("prio", priority); }
        if (descriptionSet) { sets.Add("description_html = :html"); p.Add("html", new ClobParam(descriptionHtml)); }
        if (stateId is not null) { sets.Add("state_id = :sid"); p.Add("sid", stateId.Value.ToString()); }
        var n = await c.ExecuteAsync($"UPDATE issues SET {string.Join(", ", sets)} WHERE id = :id AND deleted_at IS NULL", p, tx);
        if (n == 0) throw new EeException(404, "Not found");
        await ReplaceLinksAsync(c, tx, e, assignees, labels);
        tx.Commit();
    }

    public async Task SetParentAsync(Guid issueId, Guid? parentId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET parent_id = :par, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { par = Jx.S(parentId), now = DateTime.UtcNow, id = issueId.ToString() });
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    public async Task SetEstimatePointAsync(Guid issueId, Guid pointId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE issues SET estimate_point_id = :p, updated_by_id = :u, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { p = pointId.ToString(), u = userId.ToString(), now = DateTime.UtcNow, id = issueId.ToString() });
    }
}

// ===================== Estimates =====================

public sealed class Estimate
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Type { get; set; } = "categories";
    public bool LastUsed { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public List<EstimatePoint> Points { get; set; } = [];

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["name"] = Name, ["description"] = Description ?? "", ["type"] = Type, ["last_used"] = LastUsed,
            ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId, ["created_at"] = Jx.U(CreatedAt), ["updated_at"] = Jx.U(UpdatedAt),
        };
        Jx.Put(d, "created_by_id", CreatedById);
        Jx.Put(d, "updated_by_id", UpdatedById);
        d["points"] = Points.Select(p => p.ToJson()).ToList();
        return d;
    }
}

public sealed class EstimatePoint
{
    public Guid Id { get; set; }
    public Guid EstimateId { get; set; }
    public int PointKey { get; set; }
    public string? Description { get; set; }
    public string PointValue { get; set; } = "";
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["estimate_id"] = EstimateId, ["key"] = PointKey, ["description"] = Description ?? "", ["value"] = PointValue,
            ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId, ["created_at"] = Jx.U(CreatedAt), ["updated_at"] = Jx.U(UpdatedAt),
        };
        Jx.Put(d, "created_by_id", CreatedById);
        Jx.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed record EstimatePointInput(int Key, string Value, string Description);

public sealed class EstimateStore(IDbConnectionFactory db)
{
    private const string ECols = "id, name, description, type, last_used, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";
    private const string PCols = "id, estimate_id, point_key, description, point_value, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";

    public async Task CreateAsync(Estimate e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        e.CreatedAt = e.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"INSERT INTO estimates (id, name, description, type, last_used, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
            VALUES (:id, :name, :descr, :typ, :lu, :pid, :ws, :now, :now, :cby, :uby)",
            new
            {
                id = e.Id.ToString(), name = e.Name, descr = new ClobParam(e.Description), typ = e.Type, lu = e.LastUsed ? 1 : 0, pid = e.ProjectId.ToString(),
                ws = e.WorkspaceId.ToString(), now = e.CreatedAt, cby = Jx.S(e.CreatedById), uby = Jx.S(e.UpdatedById),
            });
    }

    public async Task<Estimate?> GetAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Estimate>($"SELECT {ECols} FROM estimates WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    public async Task<List<Estimate>> ListByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Estimate>($"SELECT {ECols} FROM estimates WHERE project_id = :pid AND deleted_at IS NULL ORDER BY created_at ASC", new { pid = projectId.ToString() })).ToList();
    }

    public async Task UpdateAsync(Estimate e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        e.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"UPDATE estimates SET name = :name, description = :descr, type = :typ, last_used = :lu, updated_at = :now, updated_by_id = :uby WHERE id = :id",
            new { name = e.Name, descr = new ClobParam(e.Description), typ = e.Type, lu = e.LastUsed ? 1 : 0, now = e.UpdatedAt, uby = Jx.S(e.UpdatedById), id = e.Id.ToString() });
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE estimate_points SET deleted_at = :now WHERE estimate_id = :id AND deleted_at IS NULL", new { now, id = id.ToString() }, tx);
        await c.ExecuteAsync("UPDATE estimates SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now, id = id.ToString() }, tx);
        tx.Commit();
    }

    public async Task<List<EstimatePoint>> ListPointsAsync(Guid estimateId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<EstimatePoint>($"SELECT {PCols} FROM estimate_points WHERE estimate_id = :id AND deleted_at IS NULL ORDER BY point_key ASC, created_at ASC",
            new { id = estimateId.ToString() })).ToList();
    }

    public async Task ReplacePointsAsync(Estimate e, IEnumerable<EstimatePointInput> points, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE estimate_points SET deleted_at = :now WHERE estimate_id = :id AND deleted_at IS NULL", new { now, id = e.Id.ToString() }, tx);
        foreach (var p in points)
            await c.ExecuteAsync(@"INSERT INTO estimate_points (id, estimate_id, point_key, description, point_value, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
                VALUES (:id, :eid, :k, :descr, :v, :pid, :ws, :now, :now, :u, :u)",
                new
                {
                    id = Guid.NewGuid().ToString(), eid = e.Id.ToString(), k = p.Key, descr = new ClobParam(p.Description), v = p.Value,
                    pid = e.ProjectId.ToString(), ws = e.WorkspaceId.ToString(), now, u = userId.ToString(),
                }, tx);
        tx.Commit();
    }

    public async Task ClearLastUsedExceptAsync(Guid projectId, Guid keepId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE estimates SET last_used = 0, updated_at = :now WHERE project_id = :pid AND id <> :keep AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, pid = projectId.ToString(), keep = keepId.ToString() });
    }
}

// ===================== Intake =====================

public sealed class IntakeRow
{
    public Guid Id { get; set; }
    public Guid IntakeId { get; set; }
    public Guid IssueId { get; set; }
    public int Status { get; set; }
    public DateTime? SnoozedTill { get; set; }
    public Guid? DuplicateToId { get; set; }
    public string? Source { get; set; }
    public string? SourceEmail { get; set; }
    public string? ExternalSource { get; set; }
    public string? ExternalId { get; set; }
    public string? Extra { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["intake_id"] = IntakeId, ["issue_id"] = IssueId, ["status"] = Status };
        Jx.Put(d, "snoozed_till", SnoozedTill);
        Jx.Put(d, "duplicate_to_id", DuplicateToId);
        d["source"] = Source ?? "";
        Jx.Put(d, "source_email", SourceEmail);
        Jx.Put(d, "external_source", ExternalSource);
        Jx.Put(d, "external_id", ExternalId);
        if (!string.IsNullOrWhiteSpace(Extra))
        {
            try { var n = JsonNode.Parse(Extra); if (n is JsonObject o && o.Count > 0) d["extra"] = n; } catch (Exception) { /* ignore */ }
        }
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["created_at"] = Jx.U(CreatedAt);
        d["updated_at"] = Jx.U(UpdatedAt);
        Jx.Put(d, "created_by_id", CreatedById);
        Jx.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class IntakeStore(IDbConnectionFactory db)
{
    public const int Pending = -2, Declined = -1, Snoozed = 0, Accepted = 1, Duplicate = 2;
    private const string Cols = @"id, intake_id, issue_id, status, snoozed_till, duplicate_to_id, source, source_email, external_source, external_id, extra,
        project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";

    public async Task<Guid> GetOrCreateDefaultAsync(Guid projectId, Guid workspaceId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        const string sel = "SELECT id FROM intakes WHERE project_id = :pid AND is_default = 1 AND deleted_at IS NULL FETCH FIRST 1 ROWS ONLY";
        var existing = await c.QueryFirstOrDefaultAsync<string>(sel, new { pid = projectId.ToString() });
        if (existing is not null) return Guid.Parse(existing);
        var id = Guid.NewGuid();
        try
        {
            var now = DateTime.UtcNow;
            await c.ExecuteAsync(@"INSERT INTO intakes (id, name, is_default, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
                VALUES (:id, 'Intake', 1, :pid, :ws, :now, :now, :u, :u)",
                new { id = id.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now, u = userId.ToString() });
            return id;
        }
        catch (OracleException e) when (e.Number == 1)
        {
            // Lost the race on the unique default-intake index: re-read the winner's row.
            var again = await c.QueryFirstAsync<string>(sel, new { pid = projectId.ToString() });
            return Guid.Parse(again);
        }
    }

    public async Task BackfillDraftIssuesAsync(Guid intakeId, Guid projectId, Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var drafts = (await c.QueryAsync<Guid>(@"SELECT id FROM issues WHERE project_id = :pid AND is_draft = 1 AND deleted_at IS NULL
            AND id NOT IN (SELECT issue_id FROM intake_issues WHERE project_id = :pid AND deleted_at IS NULL)", new { pid = projectId.ToString() })).ToList();
        var now = DateTime.UtcNow;
        foreach (var d in drafts)
            await c.ExecuteAsync(@"INSERT INTO intake_issues (id, intake_id, issue_id, status, source, project_id, workspace_id, created_at, updated_at)
                VALUES (:id, :iid, :isid, -2, 'IN_APP', :pid, :ws, :now, :now)",
                new { id = Guid.NewGuid().ToString(), iid = intakeId.ToString(), isid = d.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now });
    }

    public async Task WakeSnoozedAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(@"UPDATE intake_issues SET status = -2, snoozed_till = NULL, updated_at = :now
            WHERE project_id = :pid AND deleted_at IS NULL AND status = 0 AND snoozed_till IS NOT NULL AND snoozed_till <= :now",
            new { now = DateTime.UtcNow, pid = projectId.ToString() });
    }

    public async Task<List<IntakeRow>> ListAsync(Guid projectId, int[]? statuses, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var filter = statuses is { Length: > 0 } ? $" AND status IN ({string.Join(",", statuses)})" : "";
        return (await c.QueryAsync<IntakeRow>($"SELECT {Cols} FROM intake_issues WHERE project_id = :pid AND deleted_at IS NULL{filter} ORDER BY created_at DESC",
            new { pid = projectId.ToString() })).ToList();
    }

    public async Task<IntakeRow?> GetAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IntakeRow>($"SELECT {Cols} FROM intake_issues WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    public async Task<long> CountPendingAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<long>(@"SELECT COUNT(*) FROM intake_issues WHERE project_id = :pid AND deleted_at IS NULL
            AND (status = -2 OR (status = 0 AND snoozed_till IS NOT NULL AND snoozed_till <= :now))", new { pid = projectId.ToString(), now = DateTime.UtcNow });
    }

    /// <summary>Atomically clears the work item's draft flag and marks the intake item accepted. Returns false if either row vanished.</summary>
    public async Task<bool> AcceptAsync(Guid itemId, Guid issueId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        var a = await c.ExecuteAsync("UPDATE issues SET is_draft = 0, updated_at = :now WHERE id = :id AND deleted_at IS NULL", new { now, id = issueId.ToString() }, tx);
        if (a == 0) { tx.Rollback(); return false; }
        var b = await c.ExecuteAsync("UPDATE intake_issues SET status = 1, snoozed_till = NULL, updated_by_id = :u, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now, u = userId.ToString(), id = itemId.ToString() }, tx);
        if (b == 0) { tx.Rollback(); return false; }
        tx.Commit();
        return true;
    }

    public async Task SetStatusAsync(Guid id, int status, DateTime? snoozedTill, Guid? duplicateTo, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var dup = duplicateTo is null ? "" : ", duplicate_to_id = :dup";
        await c.ExecuteAsync($"UPDATE intake_issues SET status = :st, snoozed_till = :till{dup}, updated_by_id = :u, updated_at = :now WHERE id = :id",
            new { st = status, till = snoozedTill, dup = Jx.S(duplicateTo), u = userId.ToString(), now = DateTime.UtcNow, id = id.ToString() });
    }

    public sealed class IssueSummaryRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public int SequenceId { get; set; }
        public string? Priority { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public async Task<Dictionary<Guid, IssueSummaryRow>> IssueSummariesAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var res = new Dictionary<Guid, IssueSummaryRow>();
        foreach (var id in ids.Distinct())
        {
            var r = await c.QueryFirstOrDefaultAsync<IssueSummaryRow>(
                "SELECT id, name, sequence_id, priority, created_at FROM issues WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
            if (r is not null) res[id] = r;
        }
        return res;
    }

    public async Task<bool> IssueInProjectAsync(Guid issueId, Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM issues WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
            new { id = issueId.ToString(), pid = projectId.ToString() }) > 0;
    }
}

// ===================== Planning poker =====================

public sealed class PokerRound
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid IssueId { get; set; }
    public string Status { get; set; } = "voting";
    public Guid StartedById { get; set; }
    public string? FinalValue { get; set; }
    public Guid? FinalEstimatePointId { get; set; }
    public DateTime? RevealedAt { get; set; }
    public DateTime? FinalizedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["workspace_id"] = WorkspaceId, ["project_id"] = ProjectId, ["issue_id"] = IssueId, ["status"] = Status, ["started_by_id"] = StartedById,
        };
        if (FinalValue is not null) d["final_value"] = FinalValue;
        Jx.Put(d, "final_estimate_point_id", FinalEstimatePointId);
        Jx.Put(d, "revealed_at", RevealedAt);
        Jx.Put(d, "finalized_at", FinalizedAt);
        d["created_at"] = Jx.U(CreatedAt);
        d["updated_at"] = Jx.U(UpdatedAt);
        return d;
    }
}

public sealed class PokerVote
{
    public Guid UserId { get; set; }
    public string VoteValue { get; set; } = "";
}

public sealed class PokerStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, workspace_id, project_id, issue_id, status, started_by_id, final_value, final_estimate_point_id, revealed_at, finalized_at, created_at, updated_at";

    public async Task<PokerRound?> CurrentAsync(Guid issueId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<PokerRound>(
            $"SELECT {Cols} FROM poker_rounds WHERE issue_id = :id AND status <> 'discarded' ORDER BY created_at DESC FETCH FIRST 1 ROWS ONLY", new { id = issueId.ToString() });
    }

    public async Task CreateRoundAsync(PokerRound r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        r.CreatedAt = r.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"INSERT INTO poker_rounds (id, workspace_id, project_id, issue_id, status, started_by_id, created_at, updated_at)
            VALUES (:id, :ws, :pid, :iid, :st, :sb, :now, :now)",
            new { id = r.Id.ToString(), ws = r.WorkspaceId.ToString(), pid = r.ProjectId.ToString(), iid = r.IssueId.ToString(), st = r.Status, sb = r.StartedById.ToString(), now = r.CreatedAt });
    }

    public async Task SaveRoundAsync(PokerRound r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        r.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"UPDATE poker_rounds SET status = :st, final_value = :fv, final_estimate_point_id = :fp, revealed_at = :ra, finalized_at = :fa, updated_at = :now WHERE id = :id",
            new { st = r.Status, fv = r.FinalValue, fp = Jx.S(r.FinalEstimatePointId), ra = r.RevealedAt, fa = r.FinalizedAt, now = r.UpdatedAt, id = r.Id.ToString() });
    }

    public async Task<List<PokerRound>> HistoryAsync(Guid issueId, int limit, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<PokerRound>(
            $"SELECT {Cols} FROM poker_rounds WHERE issue_id = :id AND status = 'finalized' ORDER BY finalized_at DESC FETCH FIRST {limit} ROWS ONLY", new { id = issueId.ToString() })).ToList();
    }

    public async Task UpsertVoteAsync(Guid roundId, Guid userId, string value, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var p = new { rid = roundId.ToString(), usr = userId.ToString(), v = value, now = DateTime.UtcNow };
        const string upd = "UPDATE poker_votes SET vote_value = :v, updated_at = :now WHERE round_id = :rid AND user_id = :usr";
        if (await c.ExecuteAsync(upd, p) > 0) return;
        try
        {
            await c.ExecuteAsync("INSERT INTO poker_votes (id, round_id, user_id, vote_value, created_at, updated_at) VALUES (:id, :rid, :usr, :v, :now, :now)",
                new { id = Guid.NewGuid().ToString(), p.rid, p.usr, p.v, p.now });
        }
        catch (OracleException e) when (e.Number == 1) { await c.ExecuteAsync(upd, p); }
    }

    public async Task DeleteVoteAsync(Guid roundId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM poker_votes WHERE round_id = :rid AND user_id = :usr", new { rid = roundId.ToString(), usr = userId.ToString() });
    }

    public async Task<List<PokerVote>> VotesAsync(Guid roundId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<PokerVote>("SELECT user_id, vote_value FROM poker_votes WHERE round_id = :rid ORDER BY created_at", new { rid = roundId.ToString() })).ToList();
    }
}
