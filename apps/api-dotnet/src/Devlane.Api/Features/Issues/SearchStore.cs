using Dapper;
using Devlane.Api.Data;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.Issues;

public sealed class SearchHit
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public Guid? ProjectId { get; set; }
    public string? ProjectIdentifier { get; set; }
    public int? SequenceId { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        IJ.Put(d, "project_id", ProjectId);
        IJ.Put(d, "project_identifier", ProjectIdentifier);
        if (SequenceId is not null) d["sequence_id"] = SequenceId;
        return d;
    }
}

public sealed class SearchResults
{
    public List<SearchHit> Issue { get; } = [];
    public List<SearchHit> Epic { get; } = [];
    public List<SearchHit> Cycle { get; } = [];
    public List<SearchHit> Module { get; } = [];
    public List<SearchHit> View { get; } = [];
    public List<SearchHit> Page { get; } = [];
    public List<SearchHit> Project { get; } = [];

    public Dictionary<string, object?> ToJson() => new()
    {
        ["issue"] = Issue.Select(h => h.ToJson()).ToList(), ["epic"] = Epic.Select(h => h.ToJson()).ToList(),
        ["cycle"] = Cycle.Select(h => h.ToJson()).ToList(), ["module"] = Module.Select(h => h.ToJson()).ToList(),
        ["view"] = View.Select(h => h.ToJson()).ToList(), ["page"] = Page.Select(h => h.ToJson()).ToList(),
        ["project"] = Project.Select(h => h.ToJson()).ToList(),
    };
}

/// <summary>Port of store.SearchStore. Groups whose tables belong to other features are skipped when the table is missing.</summary>
public sealed class SearchStore(IDbConnectionFactory db, ILogger<SearchStore> log)
{
    private static string LikePattern(string q) => "%" + q.ToLowerInvariant().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private static string Vis(string alias, bool seeAll) => seeAll ? "" :
        $" AND ({alias}.network = 2 OR {alias}.id IN (SELECT pm.project_id FROM project_members pm WHERE pm.member_id = :vusr AND pm.deleted_at IS NULL))";

    public async Task<SearchResults> SearchAsync(Guid workspaceId, string query, Guid? projectId, int limit, Guid userId, bool seeAll, CancellationToken ct = default)
    {
        var res = new SearchResults();
        var pat = LikePattern(query);
        using var c = await db.OpenAsync(ct);
        var all = new Dictionary<string, string> { ["ws"] = workspaceId.ToString(), ["pat"] = pat, ["vusr"] = userId.ToString() };
        if (projectId is not null) all["pid"] = projectId.Value.ToString();
        // ODP.NET (BindByName) rejects bind parameters that the statement does not reference, so only pass the ones present.
        Task<IEnumerable<SearchHit>> Run(string sql)
        {
            var p = new DynamicParameters();
            foreach (var (k, v) in all) if (sql.Contains(":" + k)) p.Add(k, v);
            return c.QueryAsync<SearchHit>(sql, p);
        }
        var pj = projectId is null ? "" : " AND {0}.project_id = :pid";

        async Task Issues(int epic, List<SearchHit> dst) => dst.AddRange(await Run(
            $@"SELECT i.id, i.name, i.project_id, i.sequence_id, p.identifier AS project_identifier FROM issues i
               JOIN projects p ON p.id = i.project_id AND p.deleted_at IS NULL
               WHERE i.workspace_id = :ws AND i.deleted_at IS NULL AND i.archived_at IS NULL AND i.is_epic = {epic}
               AND (LOWER(i.name) LIKE :pat ESCAPE '\' OR LOWER(p.identifier || '-' || i.sequence_id) LIKE :pat ESCAPE '\'){string.Format(pj, "i")}{Vis("p", seeAll)}
               ORDER BY i.updated_at DESC FETCH FIRST {limit} ROWS ONLY"));

        async Task Named(string table, bool hasArchived, List<SearchHit> dst)
        {
            try
            {
                dst.AddRange(await Run(
                    $@"SELECT e.id, e.name, e.project_id, p.identifier AS project_identifier FROM {table} e
                       JOIN projects p ON p.id = e.project_id AND p.deleted_at IS NULL
                       WHERE e.workspace_id = :ws AND e.deleted_at IS NULL AND LOWER(e.name) LIKE :pat ESCAPE '\'
                       {(hasArchived ? "AND e.archived_at IS NULL" : "")}{string.Format(pj, "e")}{Vis("p", seeAll)}
                       ORDER BY e.name ASC FETCH FIRST {limit} ROWS ONLY"));
            }
            catch (OracleException e) when (e.Number is 942 or 904)
            {
                log.LogDebug("search: skipping {Table}: {Error}", table, e.Message);
            }
        }

        await Issues(0, res.Issue);
        await Issues(1, res.Epic);
        await Named("cycles", true, res.Cycle);
        await Named("modules", false, res.Module);
        await Named("views", false, res.View);
        if (projectId is not null) return res;

        try
        {
            res.Page.AddRange(await Run(
                $@"SELECT id, name, project_id, project_identifier FROM (
                     SELECT pg.id, pg.name, vp.id AS project_id, vp.identifier AS project_identifier,
                            ROW_NUMBER() OVER (PARTITION BY pg.id ORDER BY pp.created_at ASC) AS rn
                     FROM pages pg
                     JOIN project_pages pp ON pp.page_id = pg.id AND pp.deleted_at IS NULL
                     JOIN projects vp ON vp.id = pp.project_id AND vp.deleted_at IS NULL{Vis("vp", seeAll)}
                     WHERE pg.workspace_id = :ws AND pg.deleted_at IS NULL AND pg.archived_at IS NULL AND LOWER(pg.name) LIKE :pat ESCAPE '\'
                       AND (pg.access_level = 0 OR pg.owned_by_id = :vusr)
                   ) WHERE rn = 1 ORDER BY name ASC FETCH FIRST {limit} ROWS ONLY"));
        }
        catch (OracleException e) when (e.Number is 942 or 904) { log.LogDebug("search: skipping pages: {Error}", e.Message); }

        res.Project.AddRange(await Run(
            $@"SELECT p.id, p.name, p.id AS project_id, p.identifier AS project_identifier FROM projects p
               WHERE p.workspace_id = :ws AND p.deleted_at IS NULL AND (LOWER(p.name) LIKE :pat ESCAPE '\' OR LOWER(p.identifier) LIKE :pat ESCAPE '\'){Vis("p", seeAll)}
               ORDER BY p.name ASC FETCH FIRST {limit} ROWS ONLY"));
        return res;
    }
}
