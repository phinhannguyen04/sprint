using Dapper;
using Devlane.Application.Integrations;
using Devlane.Domain.Integrations;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Integrations;

/// <summary>Port of GithubRepositoryStore, GithubRepositorySyncStore, GithubIssueSyncStore and GithubWebhookEventStore.</summary>
public sealed class GithubStore(IDbConnectionFactory db) : IGithubStore
{
    private const string RepoCols = "id, name, url, config, repository_id, owner, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";
    private const string SyncCols = @"id, repository_id, actor_id, workspace_integration_id, label_id, project_id, workspace_id, auto_link, auto_close_on_merge,
        in_progress_state_id, done_state_id, created_at, updated_at, created_by_id, updated_by_id";
    private const string LinkCols = @"id, repo_issue_id, github_issue_id, issue_url, issue_id, repository_sync_id, project_id, workspace_id, kind, state, title,
        draft, merged_at, closed_at, author_login, base_branch, head_branch, detection_source, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task CreateRepoAsync(GithubRepositoryRow r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO github_repositories (id, name, url, config, repository_id, owner, project_id, workspace_id, created_by_id, updated_by_id)
              VALUES (:p_id, :p_name, :p_url, :p_cfg, :p_rid, :p_owner, :p_proj, :p_ws, :p_cb, :p_cb)",
            new
            {
                p_id = r.Id.ToString(),
                p_name = r.Name,
                p_url = new ClobParam(r.Url),
                p_cfg = new ClobParam("{}"),
                p_rid = r.RepositoryId,
                p_owner = r.Owner,
                p_proj = r.ProjectId.ToString(),
                p_ws = r.WorkspaceId.ToString(),
                p_cb = r.CreatedById?.ToString(),
            });
        var fresh = await c.QuerySingleAsync<GithubRepositoryRow>($"SELECT {RepoCols} FROM github_repositories WHERE id = :p_id", new { p_id = r.Id.ToString() });
        r.CreatedAt = fresh.CreatedAt;
        r.UpdatedAt = fresh.UpdatedAt;
        r.Config = fresh.Config;
    }

    /// <inheritdoc />
    public async Task<GithubRepositoryRow?> GetRepoAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<GithubRepositoryRow>(
            $"SELECT {RepoCols} FROM github_repositories WHERE id = :p_id AND deleted_at IS NULL", new { p_id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task DeleteRepoAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE github_repositories SET deleted_at = :p_now WHERE id = :p_id AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_id = id.ToString() });
    }

    // ---- repository syncs ----
    /// <inheritdoc />
    public async Task CreateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO github_repository_syncs (id, repository_id, credentials, actor_id, workspace_integration_id, project_id, workspace_id,
                    auto_link, auto_close_on_merge, created_by_id, updated_by_id)
              VALUES (:p_id, :p_repo, :p_cred, :p_actor, :p_wi, :p_proj, :p_ws, :p_al, :p_ac, :p_cb, :p_cb)",
            new
            {
                p_id = s.Id.ToString(),
                p_repo = s.RepositoryId.ToString(),
                p_cred = new ClobParam("{}"),
                p_actor = s.ActorId.ToString(),
                p_wi = s.WorkspaceIntegrationId.ToString(),
                p_proj = s.ProjectId.ToString(),
                p_ws = s.WorkspaceId.ToString(),
                p_al = s.AutoLink ? 1 : 0,
                p_ac = s.AutoCloseOnMerge ? 1 : 0,
                p_cb = s.CreatedById?.ToString(),
            });
        var fresh = await c.QuerySingleAsync<GithubRepositorySyncRow>($"SELECT {SyncCols} FROM github_repository_syncs WHERE id = :p_id", new { p_id = s.Id.ToString() });
        s.CreatedAt = fresh.CreatedAt;
        s.UpdatedAt = fresh.UpdatedAt;
    }

    /// <inheritdoc />
    public async Task<GithubRepositorySyncRow?> GetSyncByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<GithubRepositorySyncRow>(
            $"SELECT {SyncCols} FROM github_repository_syncs WHERE project_id = :p_proj AND deleted_at IS NULL", new { p_proj = projectId.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GithubRepositorySyncRow>> ListSyncsByGithubRepoAsync(Guid workspaceId, long repositoryId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<GithubRepositorySyncRow>(
            @"SELECT s.id, s.repository_id, s.actor_id, s.workspace_integration_id, s.label_id, s.project_id, s.workspace_id, s.auto_link,
                     s.auto_close_on_merge, s.in_progress_state_id, s.done_state_id, s.created_at, s.updated_at, s.created_by_id, s.updated_by_id
              FROM github_repository_syncs s INNER JOIN github_repositories r ON r.id = s.repository_id AND r.deleted_at IS NULL
              WHERE s.workspace_id = :p_ws AND r.repository_id = :p_rid AND s.deleted_at IS NULL",
            new { p_ws = workspaceId.ToString(), p_rid = repositoryId })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        s.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE github_repository_syncs SET auto_link = :p_al, auto_close_on_merge = :p_ac, in_progress_state_id = :p_ip, done_state_id = :p_done,
                     updated_by_id = :p_ub, updated_at = :p_now WHERE id = :p_id",
            new
            {
                p_al = s.AutoLink ? 1 : 0,
                p_ac = s.AutoCloseOnMerge ? 1 : 0,
                p_ip = s.InProgressStateId?.ToString(),
                p_done = s.DoneStateId?.ToString(),
                p_ub = s.UpdatedById?.ToString(),
                p_now = s.UpdatedAt,
                p_id = s.Id.ToString(),
            });
    }

    /// <inheritdoc />
    public async Task DeleteSyncAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE github_repository_syncs SET deleted_at = :p_now WHERE id = :p_id AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_id = id.ToString() });
    }

    // ---- PR <-> issue links ----
    /// <inheritdoc />
    public async Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByIssueAsync(Guid issueId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<GithubIssueSyncRow>(
            $"SELECT {LinkCols} FROM github_issue_syncs WHERE issue_id = :p_issue AND deleted_at IS NULL ORDER BY updated_at DESC",
            new { p_issue = issueId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByPrAsync(Guid syncId, long repoIssueId, string kind, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<GithubIssueSyncRow>(
            $"SELECT {LinkCols} FROM github_issue_syncs WHERE repository_sync_id = :p_sync AND repo_issue_id = :p_rid AND kind = :p_kind AND deleted_at IS NULL",
            new { p_sync = syncId.ToString(), p_rid = repoIssueId, p_kind = kind })).AsList();
    }

    /// <inheritdoc />
    public async Task<GithubIssueSyncRow?> GetLinkAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<GithubIssueSyncRow>(
            $"SELECT {LinkCols} FROM github_issue_syncs WHERE id = :p_id AND deleted_at IS NULL", new { p_id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task DeleteLinkAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE github_issue_syncs SET deleted_at = :p_now WHERE id = :p_id AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_id = id.ToString() });
    }

    /// <summary>Creates or refreshes the link for a (sync, repo_issue, issue, kind) tuple.</summary>
    public async Task<GithubIssueSyncRow> UpsertLinkAsync(GithubIssueSyncRow g, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var existingId = await c.QueryFirstOrDefaultAsync<string>(
            @"SELECT id FROM github_issue_syncs WHERE repository_sync_id = :p_sync AND repo_issue_id = :p_rid AND issue_id = :p_issue
                     AND kind = :p_kind AND deleted_at IS NULL",
            new { p_sync = g.RepositorySyncId.ToString(), p_rid = g.RepoIssueId, p_issue = g.IssueId.ToString(), p_kind = g.Kind });
        if (existingId is null)
        {
            g.Id = Guid.NewGuid();
            await c.ExecuteAsync(
                @"INSERT INTO github_issue_syncs (id, repo_issue_id, github_issue_id, issue_url, issue_id, repository_sync_id, project_id, workspace_id, kind,
                        state, title, draft, merged_at, closed_at, author_login, base_branch, head_branch, detection_source, created_by_id, updated_by_id)
                  VALUES (:p_id, :p_rid, :p_gid, :p_url, :p_issue, :p_sync, :p_proj, :p_ws, :p_kind, :p_state, :p_title, :p_draft, :p_merged, :p_closed,
                        :p_author, :p_base, :p_head, :p_det, :p_cb, :p_cb)",
                new
                {
                    p_id = g.Id.ToString(),
                    p_rid = g.RepoIssueId,
                    p_gid = g.GithubIssueId,
                    p_url = new ClobParam(g.IssueUrl),
                    p_issue = g.IssueId.ToString(),
                    p_sync = g.RepositorySyncId.ToString(),
                    p_proj = g.ProjectId.ToString(),
                    p_ws = g.WorkspaceId.ToString(),
                    p_kind = g.Kind,
                    p_state = g.State,
                    p_title = Trunc(g.Title, 1024),
                    p_draft = g.Draft ? 1 : 0,
                    p_merged = g.MergedAt,
                    p_closed = g.ClosedAt,
                    p_author = Trunc(g.AuthorLogin, 255),
                    p_base = Trunc(g.BaseBranch, 255),
                    p_head = Trunc(g.HeadBranch, 255),
                    p_det = g.DetectionSource,
                    p_cb = g.CreatedById?.ToString(),
                });
        }
        else
        {
            g.Id = Guid.Parse(existingId);
            await c.ExecuteAsync(
                @"UPDATE github_issue_syncs SET github_issue_id = :p_gid, issue_url = :p_url, state = :p_state, title = :p_title, draft = :p_draft,
                         merged_at = :p_merged, closed_at = :p_closed, author_login = :p_author, base_branch = :p_base, head_branch = :p_head,
                         detection_source = CASE WHEN :p_det IS NULL THEN detection_source ELSE :p_det END, updated_at = :p_now WHERE id = :p_id",
                new
                {
                    p_gid = g.GithubIssueId,
                    p_url = new ClobParam(g.IssueUrl),
                    p_state = g.State,
                    p_title = Trunc(g.Title, 1024),
                    p_draft = g.Draft ? 1 : 0,
                    p_merged = g.MergedAt,
                    p_closed = g.ClosedAt,
                    p_author = Trunc(g.AuthorLogin, 255),
                    p_base = Trunc(g.BaseBranch, 255),
                    p_head = Trunc(g.HeadBranch, 255),
                    p_det = string.IsNullOrEmpty(g.DetectionSource) ? null : g.DetectionSource,
                    p_now = DateTime.UtcNow,
                    p_id = g.Id.ToString(),
                });
        }
        return await c.QuerySingleAsync<GithubIssueSyncRow>($"SELECT {LinkCols} FROM github_issue_syncs WHERE id = :p_id", new { p_id = g.Id.ToString() });
    }

    /// <summary>Cắt chuỗi theo độ dài tối đa.</summary>
    private static string? Trunc(string? s, int n) => s is null ? null : s.Length <= n ? s : s[..n];

    /// <inheritdoc />
    public async Task<Dictionary<Guid, IssueSummary>> SummaryForIssuesAsync(Guid projectId, IReadOnlyList<Guid> issueIds, CancellationToken ct)
    {
        var o = new Dictionary<Guid, IssueSummary>();
        if (issueIds.Count == 0)
        {
            return o;
        }
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        p.Add("p_proj", projectId.ToString());
        var names = new List<string>();
        for (var i = 0; i < issueIds.Count; i++)
        {
            p.Add("p_i" + i, issueIds[i].ToString());
            names.Add(":p_i" + i);
        }
        var inList = string.Join(",", names);
        var rows = await c.QueryAsync<IssueSummary>(
            $@"SELECT issue_id, COUNT(*) AS total,
                      SUM(CASE WHEN state = 'open' THEN 1 ELSE 0 END) AS open,
                      SUM(CASE WHEN state = 'merged' THEN 1 ELSE 0 END) AS merged,
                      SUM(CASE WHEN state = 'closed' THEN 1 ELSE 0 END) AS closed,
                      SUM(CASE WHEN draft = 1 THEN 1 ELSE 0 END) AS draft
               FROM github_issue_syncs
               WHERE project_id = :p_proj AND issue_id IN ({inList}) AND deleted_at IS NULL AND kind = 'pull_request'
               GROUP BY issue_id", p);
        var latest = (await c.QueryAsync<(string IssueId, string State)>(
            $@"SELECT issue_id, state FROM (
                   SELECT issue_id, state, ROW_NUMBER() OVER (PARTITION BY issue_id ORDER BY updated_at DESC) AS rn
                   FROM github_issue_syncs
                   WHERE project_id = :p_proj AND issue_id IN ({inList}) AND deleted_at IS NULL AND kind = 'pull_request'
               ) WHERE rn = 1", p)).ToDictionary(x => x.IssueId, x => x.State, StringComparer.OrdinalIgnoreCase);
        foreach (var r in rows)
        {
            r.LatestState = latest.TryGetValue(r.IssueId.ToString(), out var s) ? s : "";
            o[r.IssueId] = r;
        }
        return o;
    }

    // ---- inbound webhook log ----
    /// <inheritdoc />
    public async Task<bool> EventExistsAsync(string deliveryId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM github_webhook_events WHERE delivery_id = :p_d", new { p_d = deliveryId }) > 0;
    }

    /// <summary>Returns false when the delivery id was already recorded (unique violation: concurrent duplicate).</summary>
    public async Task<bool> CreateEventAsync(Guid id, string deliveryId, string ev, string? action, long? installationId, string? repoFullName, string payloadJson, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        try
        {
            await c.ExecuteAsync(
                @"INSERT INTO github_webhook_events (id, delivery_id, event, action, installation_id, repository_full_name, payload, status)
                  VALUES (:p_id, :p_d, :p_ev, :p_action, :p_inst, :p_repo, :p_payload, 'received')",
                new
                {
                    p_id = id.ToString(),
                    p_d = deliveryId,
                    p_ev = Trunc(ev, 64),
                    p_action = Trunc(action, 64),
                    p_inst = installationId,
                    p_repo = Trunc(repoFullName, 500),
                    p_payload = new ClobParam(payloadJson),
                });
            return true;
        }
        catch (OracleException e) when (e.Number == 1)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task MarkEventProcessedAsync(Guid id, string status, string? error, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE github_webhook_events SET status = :p_s, error = :p_e, processed_at = :p_now WHERE id = :p_id",
            new { p_s = status, p_e = new ClobParam(error), p_now = DateTime.UtcNow, p_id = id.ToString() });
    }
}
