using Dapper;
using Devlane.Application.Analytics;
using Devlane.Domain.Projects;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Analytics;

/// <summary>Port of store.AnalyticsStore. Reads issues/issue_assignees/issue_labels/states/labels directly.</summary>
public sealed class AnalyticsStore(IDbConnectionFactory db) : IAnalyticsStore
{
    /// <summary>Scope: all non-deleted issues of a workspace (optionally limited to one project), with project visibility applied.</summary>
    private sealed record Scope(string From, string Where, DynamicParameters Args);

    /// <summary>Dựng điều kiện WHERE và tham số theo phạm vi và quyền xem.</summary>
    private static Scope MakeScope(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll)
    {
        var a = new DynamicParameters();
        a.Add("ws", workspaceId.ToString());
        var where = "i.workspace_id = :ws AND i.deleted_at IS NULL AND p.deleted_at IS NULL";
        if (projectId is not null)
        {
            where += " AND i.project_id = :proj";
            a.Add("proj", projectId.Value.ToString());
        }
        if (!seeAll)
        {
            where += " AND (p.network = :pub OR p.id IN (SELECT pm.project_id FROM project_members pm WHERE pm.member_id = :usr AND pm.deleted_at IS NULL))";
            a.Add("pub", (int)ProjectNetwork.Public);
            a.Add("usr", userId.ToString());
        }
        return new Scope("issues i JOIN projects p ON i.project_id = p.id", where, a);
    }

    /// <summary>Đổ kết quả đếm theo nhóm vào dictionary.</summary>
    private static void Fill(Dictionary<string, long> d, IEnumerable<NameCount> rows)
    {
        foreach (var r in rows)
        {
            d[r.Name ?? ""] = r.Cnt;
        }

    }

    /// <inheritdoc />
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
        {
            res.Trend.Add(new Dictionary<string, object?> { ["date"] = t.D.ToString("yyyy-MM-dd") + "T00:00:00Z", ["created"] = t.Created, ["resolved"] = t.Resolved });
        }
        return res;
    }

    /// <inheritdoc />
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
