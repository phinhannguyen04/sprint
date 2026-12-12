using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Projects;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.Integrations;

public sealed class IssueSummary
{
    public Guid IssueId { get; set; }
    public int Total { get; set; }
    public int Open { get; set; }
    public int Merged { get; set; }
    public int Closed { get; set; }
    public int Draft { get; set; }
    public string LatestState { get; set; } = "";

    public Dictionary<string, object?> ToJson() => new()
    {
        ["issue_id"] = IssueId, ["total"] = Total, ["open"] = Open, ["merged"] = Merged, ["closed"] = Closed, ["draft"] = Draft,
        ["latest_state"] = LatestState,
    };
}

/// <summary>Port of store.IntegrationStore + WorkspaceIntegrationStore.</summary>
public sealed class IntegrationStore(IDbConnectionFactory db)
{
    private const string Cols = "id, title, provider, network, description, author, webhook_url, redirect_url, metadata, verified, avatar_url, created_at, updated_at, created_by_id, updated_by_id";
    private const string WiCols = @"wi.id, wi.workspace_id, wi.actor_id, wi.integration_id, wi.api_token_id, wi.metadata, wi.config, wi.installation_id,
        wi.account_login, wi.account_type, wi.account_avatar_url, wi.suspended_at, wi.created_at, wi.updated_at, wi.created_by_id, wi.updated_by_id,
        i.provider AS provider";
    private const string WiFrom = "FROM workspace_integrations wi INNER JOIN integrations i ON i.id = wi.integration_id";

    private static string J(string? s) => string.IsNullOrWhiteSpace(s) ? "{}" : s;

    public async Task<IReadOnlyList<IntegrationRow>> ListAsync(CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IntegrationRow>($"SELECT {Cols} FROM integrations ORDER BY title ASC")).AsList();
    }

    public async Task<IntegrationRow?> GetByProviderAsync(string provider, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IntegrationRow>($"SELECT {Cols} FROM integrations WHERE provider = :p_provider", new { p_provider = provider });
    }

    public async Task<WorkspaceIntegrationRow?> GetWiByIdAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.id = :p_id AND wi.deleted_at IS NULL", new { p_id = id.ToString() });
    }

    public async Task<WorkspaceIntegrationRow?> GetWiByInstallationAsync(long installationId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.installation_id = :p_inst AND wi.deleted_at IS NULL", new { p_inst = installationId });
    }

    public async Task<WorkspaceIntegrationRow?> GetWiByWorkspaceAndProviderAsync(Guid workspaceId, string provider, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.workspace_id = :p_ws AND i.provider = :p_provider AND wi.deleted_at IS NULL",
            new { p_ws = workspaceId.ToString(), p_provider = provider });
    }

    public async Task<IReadOnlyList<WorkspaceIntegrationRow>> ListWiByWorkspaceAsync(Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.workspace_id = :p_ws AND wi.deleted_at IS NULL ORDER BY wi.created_at DESC",
            new { p_ws = workspaceId.ToString() })).AsList();
    }

    public async Task CreateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO workspace_integrations (id, workspace_id, actor_id, integration_id, metadata, config, installation_id, account_login,
                    account_type, account_avatar_url, created_by_id, updated_by_id)
              VALUES (:p_id, :p_ws, :p_actor, :p_integ, :p_meta, :p_cfg, :p_inst, :p_login, :p_type, :p_avatar, :p_cb, :p_cb)",
            new
            {
                p_id = w.Id.ToString(), p_ws = w.WorkspaceId.ToString(), p_actor = w.ActorId.ToString(), p_integ = w.IntegrationId.ToString(),
                p_meta = new ClobParam(J(w.Metadata)), p_cfg = new ClobParam(J(w.Config)), p_inst = w.InstallationId, p_login = w.AccountLogin,
                p_type = w.AccountType, p_avatar = new ClobParam(w.AccountAvatarUrl), p_cb = w.CreatedById?.ToString(),
            });
    }

    public async Task UpdateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"UPDATE workspace_integrations SET actor_id = :p_actor, metadata = :p_meta, config = :p_cfg, installation_id = :p_inst,
                     account_login = :p_login, account_type = :p_type, account_avatar_url = :p_avatar, suspended_at = :p_susp,
                     updated_by_id = :p_ub, updated_at = :p_now WHERE id = :p_id",
            new
            {
                p_actor = w.ActorId.ToString(), p_meta = new ClobParam(J(w.Metadata)), p_cfg = new ClobParam(J(w.Config)), p_inst = w.InstallationId,
                p_login = w.AccountLogin, p_type = w.AccountType, p_avatar = new ClobParam(w.AccountAvatarUrl), p_susp = w.SuspendedAt,
                p_ub = w.UpdatedById?.ToString(), p_now = DateTime.UtcNow, p_id = w.Id.ToString(),
            });
    }

    /// <summary>Un-deletes a soft-deleted row so the (workspace_id, integration_id) unique constraint doesn't block a re-install.</summary>
    public async Task<WorkspaceIntegrationRow?> ReviveWiAsync(Guid workspaceId, Guid integrationId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var id = await c.QueryFirstOrDefaultAsync<string>(
            "SELECT id FROM workspace_integrations WHERE workspace_id = :p_ws AND integration_id = :p_integ AND deleted_at IS NOT NULL",
            new { p_ws = workspaceId.ToString(), p_integ = integrationId.ToString() });
        if (id is null) return null;
        await c.ExecuteAsync("UPDATE workspace_integrations SET deleted_at = NULL, suspended_at = NULL, updated_at = :p_now WHERE id = :p_id",
            new { p_now = DateTime.UtcNow, p_id = id });
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>($"SELECT {WiCols} {WiFrom} WHERE wi.id = :p_id", new { p_id = id });
    }

    public async Task DeleteWiAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE workspace_integrations SET deleted_at = :p_now WHERE id = :p_id AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_id = id.ToString() });
    }

    public async Task MarkSuspendedAsync(Guid id, bool suspended, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE workspace_integrations SET suspended_at = :p_susp, updated_at = :p_now WHERE id = :p_id",
            new { p_susp = suspended ? DateTime.UtcNow : (DateTime?)null, p_now = DateTime.UtcNow, p_id = id.ToString() });
    }
}

/// <summary>Port of GithubRepositoryStore, GithubRepositorySyncStore, GithubIssueSyncStore and GithubWebhookEventStore.</summary>
public sealed class GithubStore(IDbConnectionFactory db)
{
    private const string RepoCols = "id, name, url, config, repository_id, owner, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";
    private const string SyncCols = @"id, repository_id, actor_id, workspace_integration_id, label_id, project_id, workspace_id, auto_link, auto_close_on_merge,
        in_progress_state_id, done_state_id, created_at, updated_at, created_by_id, updated_by_id";
    private const string LinkCols = @"id, repo_issue_id, github_issue_id, issue_url, issue_id, repository_sync_id, project_id, workspace_id, kind, state, title,
        draft, merged_at, closed_at, author_login, base_branch, head_branch, detection_source, created_at, updated_at, created_by_id, updated_by_id";

    public async Task CreateRepoAsync(GithubRepositoryRow r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO github_repositories (id, name, url, config, repository_id, owner, project_id, workspace_id, created_by_id, updated_by_id)
              VALUES (:p_id, :p_name, :p_url, :p_cfg, :p_rid, :p_owner, :p_proj, :p_ws, :p_cb, :p_cb)",
            new
            {
                p_id = r.Id.ToString(), p_name = r.Name, p_url = new ClobParam(r.Url), p_cfg = new ClobParam("{}"), p_rid = r.RepositoryId,
                p_owner = r.Owner, p_proj = r.ProjectId.ToString(), p_ws = r.WorkspaceId.ToString(), p_cb = r.CreatedById?.ToString(),
            });
        var fresh = await c.QuerySingleAsync<GithubRepositoryRow>($"SELECT {RepoCols} FROM github_repositories WHERE id = :p_id", new { p_id = r.Id.ToString() });
        r.CreatedAt = fresh.CreatedAt; r.UpdatedAt = fresh.UpdatedAt; r.Config = fresh.Config;
    }

    public async Task<GithubRepositoryRow?> GetRepoAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<GithubRepositoryRow>(
            $"SELECT {RepoCols} FROM github_repositories WHERE id = :p_id AND deleted_at IS NULL", new { p_id = id.ToString() });
    }

    public async Task DeleteRepoAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE github_repositories SET deleted_at = :p_now WHERE id = :p_id AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_id = id.ToString() });
    }

    // ---- repository syncs ----
    public async Task CreateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO github_repository_syncs (id, repository_id, credentials, actor_id, workspace_integration_id, project_id, workspace_id,
                    auto_link, auto_close_on_merge, created_by_id, updated_by_id)
              VALUES (:p_id, :p_repo, :p_cred, :p_actor, :p_wi, :p_proj, :p_ws, :p_al, :p_ac, :p_cb, :p_cb)",
            new
            {
                p_id = s.Id.ToString(), p_repo = s.RepositoryId.ToString(), p_cred = new ClobParam("{}"), p_actor = s.ActorId.ToString(),
                p_wi = s.WorkspaceIntegrationId.ToString(), p_proj = s.ProjectId.ToString(), p_ws = s.WorkspaceId.ToString(),
                p_al = s.AutoLink ? 1 : 0, p_ac = s.AutoCloseOnMerge ? 1 : 0, p_cb = s.CreatedById?.ToString(),
            });
        var fresh = await c.QuerySingleAsync<GithubRepositorySyncRow>($"SELECT {SyncCols} FROM github_repository_syncs WHERE id = :p_id", new { p_id = s.Id.ToString() });
        s.CreatedAt = fresh.CreatedAt; s.UpdatedAt = fresh.UpdatedAt;
    }

    public async Task<GithubRepositorySyncRow?> GetSyncByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<GithubRepositorySyncRow>(
            $"SELECT {SyncCols} FROM github_repository_syncs WHERE project_id = :p_proj AND deleted_at IS NULL", new { p_proj = projectId.ToString() });
    }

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

    public async Task UpdateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        s.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE github_repository_syncs SET auto_link = :p_al, auto_close_on_merge = :p_ac, in_progress_state_id = :p_ip, done_state_id = :p_done,
                     updated_by_id = :p_ub, updated_at = :p_now WHERE id = :p_id",
            new
            {
                p_al = s.AutoLink ? 1 : 0, p_ac = s.AutoCloseOnMerge ? 1 : 0, p_ip = s.InProgressStateId?.ToString(), p_done = s.DoneStateId?.ToString(),
                p_ub = s.UpdatedById?.ToString(), p_now = s.UpdatedAt, p_id = s.Id.ToString(),
            });
    }

    public async Task DeleteSyncAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE github_repository_syncs SET deleted_at = :p_now WHERE id = :p_id AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_id = id.ToString() });
    }

    // ---- PR <-> issue links ----
    public async Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByIssueAsync(Guid issueId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<GithubIssueSyncRow>(
            $"SELECT {LinkCols} FROM github_issue_syncs WHERE issue_id = :p_issue AND deleted_at IS NULL ORDER BY updated_at DESC",
            new { p_issue = issueId.ToString() })).AsList();
    }

    public async Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByPrAsync(Guid syncId, long repoIssueId, string kind, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<GithubIssueSyncRow>(
            $"SELECT {LinkCols} FROM github_issue_syncs WHERE repository_sync_id = :p_sync AND repo_issue_id = :p_rid AND kind = :p_kind AND deleted_at IS NULL",
            new { p_sync = syncId.ToString(), p_rid = repoIssueId, p_kind = kind })).AsList();
    }

    public async Task<GithubIssueSyncRow?> GetLinkAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<GithubIssueSyncRow>(
            $"SELECT {LinkCols} FROM github_issue_syncs WHERE id = :p_id AND deleted_at IS NULL", new { p_id = id.ToString() });
    }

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
                    p_id = g.Id.ToString(), p_rid = g.RepoIssueId, p_gid = g.GithubIssueId, p_url = new ClobParam(g.IssueUrl), p_issue = g.IssueId.ToString(),
                    p_sync = g.RepositorySyncId.ToString(), p_proj = g.ProjectId.ToString(), p_ws = g.WorkspaceId.ToString(), p_kind = g.Kind,
                    p_state = g.State, p_title = Trunc(g.Title, 1024), p_draft = g.Draft ? 1 : 0, p_merged = g.MergedAt, p_closed = g.ClosedAt,
                    p_author = Trunc(g.AuthorLogin, 255), p_base = Trunc(g.BaseBranch, 255), p_head = Trunc(g.HeadBranch, 255), p_det = g.DetectionSource,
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
                    p_gid = g.GithubIssueId, p_url = new ClobParam(g.IssueUrl), p_state = g.State, p_title = Trunc(g.Title, 1024), p_draft = g.Draft ? 1 : 0,
                    p_merged = g.MergedAt, p_closed = g.ClosedAt, p_author = Trunc(g.AuthorLogin, 255), p_base = Trunc(g.BaseBranch, 255),
                    p_head = Trunc(g.HeadBranch, 255), p_det = string.IsNullOrEmpty(g.DetectionSource) ? null : g.DetectionSource, p_now = DateTime.UtcNow,
                    p_id = g.Id.ToString(),
                });
        }
        return await c.QuerySingleAsync<GithubIssueSyncRow>($"SELECT {LinkCols} FROM github_issue_syncs WHERE id = :p_id", new { p_id = g.Id.ToString() });
    }

    private static string? Trunc(string? s, int n) => s is null ? null : s.Length <= n ? s : s[..n];

    public async Task<Dictionary<Guid, IssueSummary>> SummaryForIssuesAsync(Guid projectId, IReadOnlyList<Guid> issueIds, CancellationToken ct)
    {
        var o = new Dictionary<Guid, IssueSummary>();
        if (issueIds.Count == 0) return o;
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        p.Add("p_proj", projectId.ToString());
        var names = new List<string>();
        for (var i = 0; i < issueIds.Count; i++) { p.Add("p_i" + i, issueIds[i].ToString()); names.Add(":p_i" + i); }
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
                    p_id = id.ToString(), p_d = deliveryId, p_ev = Trunc(ev, 64), p_action = Trunc(action, 64), p_inst = installationId,
                    p_repo = Trunc(repoFullName, 500), p_payload = new ClobParam(payloadJson),
                });
            return true;
        }
        catch (OracleException e) when (e.Number == 1) { return false; }
    }

    public async Task MarkEventProcessedAsync(Guid id, string status, string? error, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE github_webhook_events SET status = :p_s, error = :p_e, processed_at = :p_now WHERE id = :p_id",
            new { p_s = status, p_e = new ClobParam(error), p_now = DateTime.UtcNow, p_id = id.ToString() });
    }
}

/// <summary>Port of SlackChannelLinkStore.</summary>
public sealed class SlackLinkStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, workspace_integration_id, project_id, workspace_id, channel_id, channel_name, events, actor_id, created_at, updated_at,
        created_by_id, updated_by_id";

    public async Task<SlackChannelLinkRow?> GetByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<SlackChannelLinkRow>(
            $"SELECT {Cols} FROM slack_channel_links WHERE project_id = :p_proj AND deleted_at IS NULL", new { p_proj = projectId.ToString() });
    }

    public async Task SoftDeleteAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE slack_channel_links SET deleted_at = :p_now WHERE project_id = :p_proj AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_proj = projectId.ToString() });
    }

    public async Task<SlackChannelLinkRow> CreateAsync(SlackChannelLinkRow l, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO slack_channel_links (id, workspace_integration_id, project_id, workspace_id, channel_id, channel_name, events, actor_id, created_by_id, updated_by_id)
              VALUES (:p_id, :p_wi, :p_proj, :p_ws, :p_ch, :p_name, :p_events, :p_actor, :p_actor, :p_actor)",
            new
            {
                p_id = l.Id.ToString(), p_wi = l.WorkspaceIntegrationId.ToString(), p_proj = l.ProjectId.ToString(), p_ws = l.WorkspaceId.ToString(),
                p_ch = l.ChannelId, p_name = l.ChannelName, p_events = new ClobParam(string.IsNullOrWhiteSpace(l.Events) ? "{}" : l.Events),
                p_actor = l.ActorId.ToString(),
            });
        return await c.QuerySingleAsync<SlackChannelLinkRow>($"SELECT {Cols} FROM slack_channel_links WHERE id = :p_id", new { p_id = l.Id.ToString() });
    }

    public async Task UpdateEventsAsync(Guid id, string eventsJson, Guid actorId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE slack_channel_links SET events = :p_events, actor_id = :p_actor, updated_by_id = :p_actor, updated_at = :p_now WHERE id = :p_id",
            new { p_events = new ClobParam(eventsJson), p_actor = actorId.ToString(), p_now = DateTime.UtcNow, p_id = id.ToString() });
    }
}

/// <summary>Port of ImporterStore + ExporterStore.</summary>
public sealed class ImportExportStore(IDbConnectionFactory db)
{
    private const string ImpCols = @"id, service, status, metadata, config, total_count, processed_count, error_count, error_message, source_filename,
        project_id, workspace_id, initiated_by_id, created_at, updated_at, created_by_id, updated_by_id";

    public async Task CreateImporterAsync(ImporterRow im, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO importers (id, service, status, data, total_count, source_filename, project_id, workspace_id, initiated_by_id, created_by_id, updated_by_id)
              VALUES (:p_id, :p_service, :p_status, :p_data, :p_total, :p_file, :p_proj, :p_ws, :p_init, :p_init, :p_init)",
            new
            {
                p_id = im.Id.ToString(), p_service = im.Service, p_status = im.Status, p_data = new ClobParam(im.Data ?? "{}"), p_total = im.TotalCount,
                p_file = im.SourceFilename, p_proj = im.ProjectId?.ToString(), p_ws = im.WorkspaceId.ToString(), p_init = im.InitiatedById.ToString(),
            });
        var fresh = await c.QuerySingleAsync<ImporterRow>($"SELECT {ImpCols} FROM importers WHERE id = :p_id", new { p_id = im.Id.ToString() });
        im.CreatedAt = fresh.CreatedAt; im.UpdatedAt = fresh.UpdatedAt;
    }

    public async Task<ImporterRow?> GetImporterAsync(Guid id, bool withData, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ImporterRow>(
            $"SELECT {ImpCols}{(withData ? ", data" : "")} FROM importers WHERE id = :p_id AND deleted_at IS NULL", new { p_id = id.ToString() });
    }

    public async Task<ImporterRow?> GetImporterByProjectAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ImporterRow>(
            $"SELECT {ImpCols} FROM importers WHERE id = :p_id AND project_id = :p_proj AND deleted_at IS NULL",
            new { p_id = id.ToString(), p_proj = projectId.ToString() });
    }

    public async Task<IReadOnlyList<ImporterRow>> ListImportersByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ImporterRow>(
            $"SELECT {ImpCols} FROM importers WHERE project_id = :p_proj AND deleted_at IS NULL ORDER BY created_at DESC", new { p_proj = projectId.ToString() })).AsList();
    }

    public async Task UpdateProgressAsync(ImporterRow im, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        im.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            "UPDATE importers SET status = :p_status, processed_count = :p_proc, error_count = :p_err, error_message = :p_msg, updated_at = :p_now WHERE id = :p_id",
            new { p_status = im.Status, p_proc = im.ProcessedCount, p_err = im.ErrorCount, p_msg = new ClobParam(im.ErrorMessage), p_now = im.UpdatedAt, p_id = im.Id.ToString() });
    }

    public async Task CreateExporterAsync(ExporterRow e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO exporters (id, name, type, provider, status, filters, workspace_id, initiated_by_id)
              VALUES (:p_id, :p_name, :p_type, :p_provider, :p_status, :p_filters, :p_ws, :p_init)",
            new
            {
                p_id = e.Id.ToString(), p_name = e.Name, p_type = e.Type, p_provider = e.Provider, p_status = e.Status,
                p_filters = new ClobParam(e.Filters), p_ws = e.WorkspaceId.ToString(), p_init = e.InitiatedById.ToString(),
            });
    }

    public async Task<IReadOnlyList<ExporterRow>> ListExportersAsync(Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ExporterRow>(
            @"SELECT id, name, type, provider, status, reason, filters, created_at, updated_at, workspace_id, initiated_by_id
              FROM exporters WHERE workspace_id = :p_ws ORDER BY created_at DESC", new { p_ws = workspaceId.ToString() })).AsList();
    }
}
