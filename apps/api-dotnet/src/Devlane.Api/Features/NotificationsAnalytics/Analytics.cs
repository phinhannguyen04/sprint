using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Projects;
using Devlane.Api.Models;
using Devlane.Api.Services;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.NotificationsAnalytics;

public sealed class NameCount { public string? Name { get; set; } public long Cnt { get; set; } }
public sealed class TrendRow { public DateTime D { get; set; } public long Created { get; set; } public long Resolved { get; set; } }
public sealed class ExportRow
{
    public string Id { get; set; } = ""; public string? Name { get; set; } public string? State { get; set; }
    public string? Priority { get; set; } public string? Assignee { get; set; } public string? Labels { get; set; }
}

public sealed class AnalyticsResult
{
    public Dictionary<string, long> ByState { get; } = new();
    public Dictionary<string, long> ByPriority { get; } = new();
    public Dictionary<string, long> ByAssignee { get; } = new();
    public Dictionary<string, long> ByLabel { get; } = new();
    public List<object> Trend { get; } = new();

    public object ToJson() => new Dictionary<string, object?>
    {
        ["by_state"] = ByState, ["by_priority"] = ByPriority, ["by_assignee"] = ByAssignee, ["by_label"] = ByLabel, ["trend"] = Trend,
    };
}

/// <summary>Port of store.AnalyticsStore. Reads issues/issue_assignees/issue_labels/states/labels directly.</summary>
public sealed class AnalyticsStore(IDbConnectionFactory db)
{
    /// <summary>Scope: all non-deleted issues of a workspace (optionally limited to one project), with project visibility applied.</summary>
    private sealed record Scope(string From, string Where, DynamicParameters Args);

    private static Scope MakeScope(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll)
    {
        var a = new DynamicParameters();
        a.Add("ws", workspaceId.ToString());
        var where = "i.workspace_id = :ws AND i.deleted_at IS NULL AND p.deleted_at IS NULL";
        if (projectId is not null) { where += " AND i.project_id = :proj"; a.Add("proj", projectId.Value.ToString()); }
        if (!seeAll)
        {
            where += " AND (p.network = :pub OR p.id IN (SELECT pm.project_id FROM project_members pm WHERE pm.member_id = :usr AND pm.deleted_at IS NULL))";
            a.Add("pub", (int)Network.Public); a.Add("usr", userId.ToString());
        }
        return new Scope("issues i JOIN projects p ON i.project_id = p.id", where, a);
    }

    private static void Fill(Dictionary<string, long> d, IEnumerable<NameCount> rows) { foreach (var r in rows) d[r.Name ?? ""] = r.Cnt; }

    public async Task<AnalyticsResult> GetAsync(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll, CancellationToken ct)
    {
        var s = MakeScope(workspaceId, projectId, userId, seeAll);
        using var c = await db.OpenAsync(ct);
        var res = new AnalyticsResult();
        Fill(res.ByState, await c.QueryAsync<NameCount>(
            $"SELECT st.name AS name, COUNT(*) AS cnt FROM {s.From} JOIN states st ON i.state_id = st.id WHERE {s.Where} GROUP BY st.name", s.Args));
        Fill(res.ByPriority, await c.QueryAsync<NameCount>(
            $"SELECT NVL(i.priority, '') AS name, COUNT(*) AS cnt FROM {s.From} WHERE {s.Where} GROUP BY i.priority", s.Args));
        Fill(res.ByAssignee, await c.QueryAsync<NameCount>(
            $@"SELECT COALESCE(u.email, 'Unassigned') AS name, COUNT(DISTINCT i.id) AS cnt FROM {s.From}
               LEFT JOIN issue_assignees ia ON i.id = ia.issue_id LEFT JOIN users u ON ia.assignee_id = u.id
               WHERE {s.Where} GROUP BY u.email", s.Args));
        Fill(res.ByLabel, await c.QueryAsync<NameCount>(
            $@"SELECT l.name AS name, COUNT(*) AS cnt FROM {s.From}
               JOIN issue_labels il ON il.issue_id = i.id JOIN labels l ON il.label_id = l.id
               WHERE {s.Where} GROUP BY l.name", s.Args));

        IEnumerable<TrendRow> trend;
        try
        {
            trend = await c.QueryAsync<TrendRow>(
                $@"WITH events AS (
                     SELECT TRUNC(i.created_at) AS d, 1 AS created, 0 AS resolved FROM {s.From} WHERE {s.Where}
                     UNION ALL
                     SELECT TRUNC(a.created_at) AS d, 0 AS created, 1 AS resolved
                     FROM {s.From} JOIN issue_activities a ON a.issue_id = i.id
                     JOIN states st ON st.id = TO_CHAR(SUBSTR(a.new_value, 1, 36))
                     WHERE {s.Where} AND a.field = 'state_id' AND st.""group"" IN ('completed', 'cancelled'))
                   SELECT d, SUM(created) AS created, SUM(resolved) AS resolved FROM events WHERE d IS NOT NULL GROUP BY d ORDER BY d", s.Args);
        }
        catch (OracleException e) when (e.Number == 942) // issue_activities not created yet: only creations are known
        {
            trend = await c.QueryAsync<TrendRow>(
                $"SELECT TRUNC(i.created_at) AS d, COUNT(*) AS created, 0 AS resolved FROM {s.From} WHERE {s.Where} GROUP BY TRUNC(i.created_at) ORDER BY 1", s.Args);
        }
        foreach (var t in trend)
            res.Trend.Add(new Dictionary<string, object?> { ["date"] = t.D.ToString("yyyy-MM-dd") + "T00:00:00Z", ["created"] = t.Created, ["resolved"] = t.Resolved });
        return res;
    }

    public async Task<List<ExportRow>> ExportAsync(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll, CancellationToken ct)
    {
        var s = MakeScope(workspaceId, projectId, userId, seeAll);
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ExportRow>(
            $@"SELECT i.id AS id, i.name AS name, st.name AS state, i.priority AS priority,
                      LISTAGG(DISTINCT u.email, ', ' ON OVERFLOW TRUNCATE) WITHIN GROUP (ORDER BY u.email) AS assignee,
                      LISTAGG(DISTINCT l.name, ', ' ON OVERFLOW TRUNCATE) WITHIN GROUP (ORDER BY l.name) AS labels
               FROM {s.From} JOIN states st ON i.state_id = st.id
               LEFT JOIN issue_assignees ia ON i.id = ia.issue_id LEFT JOIN users u ON ia.assignee_id = u.id
               LEFT JOIN issue_labels il ON i.id = il.issue_id LEFT JOIN labels l ON il.label_id = l.id
               WHERE {s.Where} GROUP BY i.id, i.name, st.name, i.priority", s.Args)).AsList();
    }
}

/// <summary>Port of service.AnalyticsService.</summary>
public sealed class AnalyticsService(AnalyticsStore store, WorkspaceService wss, ProjectService projects)
{
    public async Task<AnalyticsResult> WorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await wss.GetWithRoleAsync(slug, userId, ct);
        return await store.GetAsync(w.Id, null, userId, role >= Roles.Admin, ct);
    }

    public async Task<AnalyticsResult> ProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        return await store.GetAsync(a.Workspace.Id, projectId, userId, true, ct);
    }

    public async Task<List<ExportRow>> ExportWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await wss.GetWithRoleAsync(slug, userId, ct);
        return await store.ExportAsync(w.Id, null, userId, role >= Roles.Admin, ct);
    }

    public async Task<List<ExportRow>> ExportProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        return await store.ExportAsync(a.Workspace.Id, projectId, userId, true, ct);
    }
}
