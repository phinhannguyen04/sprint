using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Devlane.Application.Common;
using Devlane.Application.Common.Security;
using Devlane.Application.Instance;
using Devlane.Application.Integrations.GitHub;
using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Integrations;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Integrations;

/// <summary>Tích hợp chung, liên kết kênh Slack, đồng bộ repository GitHub và liên kết pull request.</summary>
public sealed partial class IntegrationService(ISlackClient slack, IGitHubClientFactory gitHubClients,
    IIntegrationStore integrations, IGithubStore github, ISlackLinkStore slackLinks, IIssueTouchStore issues, WorkspaceService wss, IProjectStore projects,
    IStateStore states, IInstanceSettings settings, ILogger<IntegrationService> log)
{

    /// <summary>Biểu thức chính quy nhận diện URL pull request GitHub.</summary>
    [GeneratedRegex(@"^https?://github\.com/([^/\s]+)/([^/\s]+)/pull/(\d+)")] private static partial Regex PrUrlRx();

    // ---------------------------------------------------------------- access helpers
    /// <summary>Lấy workspace và vai trò của người dùng; ném lỗi nếu không có quyền.</summary>
    private async Task<(Workspace W, short Role)> MemberAsync(string slug, Guid userId, CancellationToken ct)
    {
        try
        {
            return await wss.GetWithRoleAsync(slug, userId, ct);
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<IntError>(IntError.Workspace, "workspace not found or forbidden");
        }
    }

    /// <summary>Bảo đảm người dùng là quản trị viên workspace.</summary>
    private async Task<Workspace> AdminAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await MemberAsync(slug, userId, ct);
        if (role < Roles.Admin)
        {
            throw new ServiceException<IntError>(IntError.Workspace, "workspace forbidden");
        }
        return w;
    }

    /// <summary>Bảo đảm project thuộc workspace.</summary>
    private async Task EnsureProjectAsync(Guid projectId, Guid workspaceId, CancellationToken ct)
    {
        if (!await projects.IsInWorkspaceAsync(projectId, workspaceId, ct))
        {
            throw new ServiceException<IntError>(IntError.Project, "project not found");
        }
    }

    // ---------------------------------------------------------------- GitHub App settings
    private (long AppId, string Pem, string Key)? _cachedKey;
    private IGitHubClient? _client;
    private readonly object _lock = new();

    /// <summary>Builds (and caches) the App client from the decrypted github_app section; null when not configured.</summary>
    public async Task<IGitHubClient?> GitHubClientAsync(CancellationToken ct)
    {
        var v = await settings.GetDecryptedAsync("github_app", ct);
        var idStr = (v["app_id"]?.GetValue<string>() ?? "").Trim();
        var pem = v["private_key"] is JsonValue pv && pv.TryGetValue<string>(out var ps) ? ps : "";
        if (idStr == "" || pem == "")
        {
            return null;
        }
        if (!long.TryParse(idStr, out var appId))
        {
            log.LogWarning("github_app.app_id must be a number");
            return null;
        }
        lock (_lock)
        {
            if (_client is not null && _cachedKey is { } k && k.AppId == appId && k.Pem == pem)
            {
                return _client;
            }
            try
            {
                _client = gitHubClients.Create(appId, pem);
                _cachedKey = (appId, pem, "");
                return _client;
            }
            catch (Exception e)
            {
                log.LogWarning("github app auth: {Error}", e.Message);
                _client = null;
                return null;
            }
        }
    }

    /// <summary>Lấy tên GitHub App đã cấu hình.</summary>
    public async Task<string> GitHubAppNameAsync(CancellationToken ct)
    {
        var raw = await settings.GetAsync("github_app", ct);
        return raw?["app_name"] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
    }

    /// <summary>Lấy webhook secret của GitHub App.</summary>
    public async Task<string> GitHubWebhookSecretAsync(CancellationToken ct)
    {
        var v = await settings.GetDecryptedAsync("github_app", ct);
        return v["webhook_secret"] is JsonValue s && s.TryGetValue<string>(out var x) ? x : "";
    }

    /// <summary>Lấy client id và client secret của Slack App.</summary>
    public async Task<(string ClientId, string ClientSecret)> SlackAppAsync(CancellationToken ct)
    {
        var raw = await settings.GetAsync("slack_app", ct);
        string cid = raw?["client_id"] is JsonValue c && c.TryGetValue<string>(out var a) ? a : "";
        string sec = raw?["client_secret"] is JsonValue s && s.TryGetValue<string>(out var b) ? DecryptOrEmpty(b) : "";
        return (cid, sec);
    }

    /// <summary>Giải mã một chuỗi, trả về rỗng nếu thất bại.</summary>
    private static string DecryptOrEmpty(string v)
    {
        try
        {
            return InstanceCrypto.Decrypt(v);
        }
        catch
        {
            return "";
        }
    }

    // ---------------------------------------------------------------- generic
    /// <summary>Liệt kê các tích hợp được hỗ trợ.</summary>
    public Task<IReadOnlyList<IntegrationRow>> ListAvailableAsync(CancellationToken ct) => integrations.ListAsync(ct);

    /// <summary>Liệt kê các tích hợp đã cài của workspace.</summary>
    public async Task<IReadOnlyList<WorkspaceIntegrationRow>> ListInstalledAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, _) = await MemberAsync(slug, userId, ct);
        return await integrations.ListWiByWorkspaceAsync(w.Id, ct);
    }

    /// <summary>Lấy tích hợp đã cài theo nhà cung cấp; ném lỗi nếu chưa cài.</summary>
    private async Task<WorkspaceIntegrationRow> GetByProviderAsync(string slug, string provider, Guid userId, CancellationToken ct)
    {
        var (w, _) = await MemberAsync(slug, userId, ct);
        return await integrations.GetWiByWorkspaceAndProviderAsync(w.Id, provider, ct) ?? throw new ServiceException<IntError>(IntError.NotFound, "integration not found");
    }

    /// <summary>Gỡ một tích hợp khỏi workspace (chỉ quản trị).</summary>
    public async Task UninstallAsync(string slug, string provider, Guid userId, CancellationToken ct)
    {
        var wi = await GetByProviderAsync(slug, provider, userId, ct);
        var (_, role) = await MemberAsync(slug, userId, ct);
        if (role < Roles.Admin)
        {
            throw new ServiceException<IntError>(IntError.Workspace, "workspace forbidden");
        }
        if (provider == "github" && wi.InstallationId is { } inst && await GitHubClientAsync(ct) is { } client)
        {
            client.InvalidateInstallation(inst);
        }
        await integrations.DeleteWiAsync(wi.Id, ct);
    }

    // ---------------------------------------------------------------- Slack
    /// <summary>Cài tích hợp Slack bằng access token.</summary>
    public async Task<WorkspaceIntegrationRow> InstallSlackAsync(string slug, Guid userId, string accessToken, CancellationToken ct)
    {
        var w = await AdminAsync(slug, userId, ct);
        var slk = await integrations.GetByProviderAsync("slack", ct) ?? throw new ServiceException<IntError>(IntError.NotFound, "integration not found");

        JsonObject auth;
        try
        {
            auth = await slack.AuthTestAsync(accessToken, ct);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException)
        {
            throw new ServiceException<IntError>(IntError.Upstream, "failed to verify slack token: " + e.Message);
        }
        if (auth["ok"]?.GetValue<bool>() != true)
        {
            throw new ServiceException<IntError>(IntError.Upstream, "slack token verification failed: " + (auth["error"]?.GetValue<string>() ?? ""));
        }
        var team = auth["team"]?.GetValue<string>() ?? "";
        var teamId = auth["team_id"]?.GetValue<string>() ?? "";
        var enc = InstanceCrypto.Encrypt(accessToken);

        var wi = await integrations.GetWiByWorkspaceAndProviderAsync(w.Id, "slack", ct);
        if (wi is null)
        {
            wi = new WorkspaceIntegrationRow
            {
                Id = Guid.NewGuid(),
                WorkspaceId = w.Id,
                IntegrationId = slk.Id,
                ActorId = userId,
                AccountLogin = team,
                Config = new JsonObject { ["bot_token"] = enc, ["team_id"] = teamId }.ToJsonString(),
            };
            try
            {
                await integrations.CreateWiAsync(wi, ct);
                return (await integrations.GetWiByIdAsync(wi.Id, ct))!;
            }
            catch (DuplicateKeyException)
            {
                // A soft-deleted row blocks the unique constraint: revive it and fall through to the update.
                wi = await integrations.ReviveWiAsync(w.Id, slk.Id, ct) ?? throw new ServiceException<IntError>(IntError.Upstream, "failed to save slack integration");
            }
        }
        var cfg = ResponseValues.Object(wi.Config) ?? new JsonObject();
        cfg["bot_token"] = enc;
        cfg["team_id"] = teamId;
        wi.Config = cfg.ToJsonString();
        wi.AccountLogin = team;
        wi.ActorId = userId;
        wi.UpdatedById = userId;
        await integrations.UpdateWiAsync(wi, ct);
        return wi;
    }

    /// <summary>Liệt kê các kênh Slack mà workspace truy cập được.</summary>
    public async Task<List<SlackChannel>> SlackListChannelsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var wi = await GetByProviderAsync(slug, "slack", userId, ct);
        var token = ResponseValues.Object(wi.Config)?["bot_token"] is JsonValue v && v.TryGetValue<string>(out var raw) ? raw : "";
        if (token == "")
        {
            throw new ServiceException<IntError>(IntError.Upstream, "slack bot token is missing or invalid");
        }
        token = DecryptOrEmpty(token);
        var o = await slack.ListChannelsAsync(token, ct);
        if (o["ok"]?.GetValue<bool>() != true)
        {
            throw new ServiceException<IntError>(IntError.Upstream, "slack api error: " + (o["error"]?.GetValue<string>() ?? ""));
        }
        return (o["channels"] as JsonArray)?.Select(c => new SlackChannel(c?["id"]?.GetValue<string>() ?? "", c?["name"]?.GetValue<string>() ?? "")).ToList() ?? [];
    }

    /// <summary>Liên kết một kênh Slack với project.</summary>
    public async Task<SlackChannelLinkRow> SlackLinkChannelAsync(string slug, Guid projectId, Guid userId, string channelId, string channelName, CancellationToken ct)
    {
        var w = await AdminAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        var wi = await integrations.GetWiByWorkspaceAndProviderAsync(w.Id, "slack", ct) ?? throw new ServiceException<IntError>(IntError.NotFound, "integration not found");
        await slackLinks.SoftDeleteAsync(projectId, ct); // one active channel per project
        return await slackLinks.CreateAsync(new SlackChannelLinkRow
        {
            Id = Guid.NewGuid(),
            WorkspaceIntegrationId = wi.Id,
            ProjectId = projectId,
            WorkspaceId = w.Id,
            ChannelId = channelId,
            ChannelName = channelName,
            ActorId = userId,
            Events = "{\"created\":true,\"state_changed\":true,\"commented\":true}",
        }, ct);
    }

    /// <summary>Null khi project chưa liên kết kênh nào (client nhận JSON null).</summary>
    public async Task<SlackChannelLinkRow?> SlackGetChannelAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var (w, _) = await MemberAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        return await slackLinks.GetByProjectAsync(projectId, ct);
    }

    /// <summary>Cập nhật các sự kiện gửi tới kênh Slack của project.</summary>
    public async Task<SlackChannelLinkRow> SlackUpdateChannelAsync(string slug, Guid projectId, Guid userId, JsonObject? events, CancellationToken ct)
    {
        var w = await AdminAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        var link = await slackLinks.GetByProjectAsync(projectId, ct) ?? throw new ServiceException<IntError>(IntError.NotFound, "channel link not found");
        await slackLinks.UpdateEventsAsync(link.Id, (events ?? new JsonObject()).ToJsonString(), userId, ct);
        return (await slackLinks.GetByProjectAsync(projectId, ct))!;
    }

    /// <summary>Gỡ liên kết kênh Slack khỏi project.</summary>
    public async Task SlackUnlinkChannelAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var w = await AdminAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        await slackLinks.SoftDeleteAsync(projectId, ct);
    }

    // ---------------------------------------------------------------- GitHub install
    /// <summary>Cài tích hợp GitHub theo installation id.</summary>
    public async Task<WorkspaceIntegrationRow> InstallGitHubAsync(string slug, Guid userId, long installationId, CancellationToken ct)
    {
        if (installationId <= 0)
        {
            throw new ServiceException<IntError>(IntError.BadRequest, "installation id is required");
        }
        var w = await AdminAsync(slug, userId, ct);
        var gh = await integrations.GetByProviderAsync("github", ct) ?? throw new ServiceException<IntError>(IntError.NotFound, "integration not found");
        var client = await GitHubClientAsync(ct) ?? throw new ServiceException<IntError>(IntError.AppNotConfigured, "github app is not configured");
        GhAccount account;
        try
        {
            account = (await client.GetInstallationAsync(installationId, ct)).Account;
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            throw new ServiceException<IntError>(IntError.InstallationFetch, "failed to fetch github installation: " + e.Message);
        }

        void Hydrate(WorkspaceIntegrationRow r)
        {
            r.AccountLogin = account.Login;
            r.AccountType = account.Type;
            r.AccountAvatarUrl = account.AvatarUrl;
            r.SuspendedAt = null;
            r.UpdatedById = userId;
            var m = ResponseValues.Object(r.Metadata) ?? new JsonObject();
            m["account_id"] = account.Id;
            r.Metadata = m.ToJsonString();
        }

        if (await integrations.GetWiByInstallationAsync(installationId, ct) is { } byInst)
        {
            // Refuse to re-point an installation that belongs to another workspace (the rightful owner must uninstall first).
            if (byInst.WorkspaceId != w.Id)
            {
                throw new ServiceException<IntError>(IntError.InstallationAlreadyLinked, "github installation is already linked to another workspace");
            }
            Hydrate(byInst);
            await integrations.UpdateWiAsync(byInst, ct);
            return (await integrations.GetWiByIdAsync(byInst.Id, ct))!;
        }
        if (await integrations.GetWiByWorkspaceAndProviderAsync(w.Id, "github", ct) is { } existing)
        {
            existing.InstallationId = installationId;
            Hydrate(existing);
            await integrations.UpdateWiAsync(existing, ct);
            return (await integrations.GetWiByIdAsync(existing.Id, ct))!;
        }
        var wi = new WorkspaceIntegrationRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = w.Id,
            ActorId = userId,
            IntegrationId = gh.Id,
            InstallationId = installationId,
            CreatedById = userId,
            Metadata = "{}",
            Config = "{}",
        };
        Hydrate(wi);
        try
        {
            await integrations.CreateWiAsync(wi, ct);
        }
        catch (DuplicateKeyException)
        {
            // A soft-deleted (workspace, github) row blocks the unique constraint: revive and re-point it.
            var rev = await integrations.ReviveWiAsync(w.Id, gh.Id, ct);
            if (rev is null)
            {
                throw;
            }
            rev.InstallationId = installationId;
            Hydrate(rev);
            await integrations.UpdateWiAsync(rev, ct);
            return (await integrations.GetWiByIdAsync(rev.Id, ct))!;
        }
        return (await integrations.GetWiByIdAsync(wi.Id, ct))!;
    }

    // ---------------------------------------------------------------- GitHub repo sync
    /// <summary>Liệt kê repository mà workspace truy cập được qua GitHub.</summary>
    public async Task<(List<GhRepository> Repos, int Total)> ListRepositoriesAsync(string slug, Guid userId, int page, int perPage, CancellationToken ct)
    {
        var (w, _) = await MemberAsync(slug, userId, ct);
        var wi = await integrations.GetWiByWorkspaceAndProviderAsync(w.Id, "github", ct);
        if (wi?.InstallationId is not { } inst)
        {
            throw new ServiceException<IntError>(IntError.NotFound, "integration not found");
        }
        var client = await GitHubClientAsync(ct) ?? throw new ServiceException<IntError>(IntError.AppNotConfigured, "github app is not configured");
        try
        {
            return await client.ListInstallationRepositoriesAsync(inst, page, perPage, ct);
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            throw new ServiceException<IntError>(IntError.Upstream, e.Message);
        }
    }

    /// <summary>Lấy cấu hình đồng bộ GitHub của project kèm repository.</summary>
    public async Task<(GithubRepositorySyncRow Sync, GithubRepositoryRow? Repo)> GetSyncAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var (w, _) = await MemberAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        var sync = await github.GetSyncByProjectAsync(projectId, ct) ?? throw new ServiceException<IntError>(IntError.RepoSyncNotFound, "repository sync not found");
        return (sync, await github.GetRepoAsync(sync.RepositoryId, ct));
    }

    /// <summary>Liên kết một repository GitHub với project.</summary>
    public async Task<(GithubRepositorySyncRow Sync, GithubRepositoryRow Repo)> CreateSyncAsync(string slug, Guid projectId, Guid userId, long githubRepoId,
        string owner, string name, string? url, CancellationToken ct)
    {
        if (githubRepoId <= 0 || string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(name))
        {
            throw new ServiceException<IntError>(IntError.BadRequest, "github_repository_id, owner, name are required");
        }
        var w = await AdminAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        var wi = await integrations.GetWiByWorkspaceAndProviderAsync(w.Id, "github", ct) ?? throw new ServiceException<IntError>(IntError.NotFound, "integration not found");
        if (await github.GetSyncByProjectAsync(projectId, ct) is not null)
        {
            throw new ServiceException<IntError>(IntError.RepoSyncExists, "project already linked to a github repository");
        }
        var repo = new GithubRepositoryRow
        {
            Id = Guid.NewGuid(),
            Name = name,
            Owner = owner,
            Url = url,
            RepositoryId = githubRepoId,
            ProjectId = projectId,
            WorkspaceId = w.Id,
            CreatedById = userId,
        };
        await github.CreateRepoAsync(repo, ct);
        var sync = new GithubRepositorySyncRow
        {
            Id = Guid.NewGuid(),
            RepositoryId = repo.Id,
            ActorId = userId,
            WorkspaceIntegrationId = wi.Id,
            ProjectId = projectId,
            WorkspaceId = w.Id,
            AutoLink = true,
            AutoCloseOnMerge = true,
            CreatedById = userId,
        };
        try
        {
            await github.CreateSyncAsync(sync, ct);
        }
        catch
        {
            await github.DeleteRepoAsync(repo.Id, ct);
            throw;
        }
        return (sync, repo);
    }

    /// <param name="inProgress">null = unchanged, Guid.Empty = clear.</param>
    public async Task<GithubRepositorySyncRow> UpdateSyncAsync(string slug, Guid projectId, Guid userId, bool? autoLink, bool? autoClose, Guid? inProgress, Guid? done, CancellationToken ct)
    {
        var (sync, _) = await GetSyncAsync(slug, projectId, userId, ct);
        await AdminAsync(slug, userId, ct);
        foreach (var sid in new[] { inProgress, done })
        {
            if (sid is { } g && g != Guid.Empty)
            {
                var st = await states.GetByIdAsync(g, ct);
                if (st is null || st.ProjectId != projectId)
                {
                    throw new ServiceException<IntError>(IntError.BadRequest, "invalid state");
                }
            }
        }
        if (autoLink is { } a)
        {
            sync.AutoLink = a;
        }
        if (autoClose is { } ac)
        {
            sync.AutoCloseOnMerge = ac;
        }
        if (inProgress is { } ip)
        {
            sync.InProgressStateId = ip == Guid.Empty ? null : ip;
        }
        if (done is { } d)
        {
            sync.DoneStateId = d == Guid.Empty ? null : d;
        }
        sync.UpdatedById = userId;
        await github.UpdateSyncAsync(sync, ct);
        return sync;
    }

    /// <summary>Gỡ liên kết repository khỏi project.</summary>
    public async Task DeleteSyncAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var (sync, repo) = await GetSyncAsync(slug, projectId, userId, ct);
        await AdminAsync(slug, userId, ct);
        await github.DeleteSyncAsync(sync.Id, ct);
        if (repo is not null)
        {
            await github.DeleteRepoAsync(repo.Id, ct);
        }
    }

    // ---------------------------------------------------------------- per-issue PR links
    /// <summary>Bảo đảm người dùng có quyền với issue thuộc project.</summary>
    private async Task EnsureIssueAccessAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        var (w, _) = await MemberAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        if (!await issues.ExistsInProjectAsync(issueId, projectId, ct))
        {
            throw new ServiceException<IntError>(IntError.Project, "project not found");
        }
    }

    /// <summary>Liệt kê các liên kết GitHub của issue.</summary>
    public async Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        return await github.ListLinksByIssueAsync(issueId, ct);
    }

    /// <summary>Gắn một pull request vào issue từ URL.</summary>
    public async Task<GithubIssueSyncRow> CreateLinkFromUrlAsync(string slug, Guid projectId, Guid issueId, Guid userId, string prUrl, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var m = PrUrlRx().Match(prUrl.Trim());
        if (!m.Success || !int.TryParse(m.Groups[3].Value, out var number) || number <= 0)
        {
            throw new ServiceException<IntError>(IntError.InvalidPrUrl, "invalid github pull request url");
        }
        string owner = m.Groups[1].Value, repoName = m.Groups[2].Value;
        var sync = await github.GetSyncByProjectAsync(projectId, ct) ?? throw new ServiceException<IntError>(IntError.RepoSyncNotFound, "repository sync not found");
        var repo = await github.GetRepoAsync(sync.RepositoryId, ct) ?? throw new ServiceException<IntError>(IntError.RepoSyncNotFound, "repository sync not found");
        if (!string.Equals(repo.Owner, owner, StringComparison.OrdinalIgnoreCase) || !string.Equals(repo.Name, repoName, StringComparison.OrdinalIgnoreCase))
        {
            throw new ServiceException<IntError>(IntError.PrRepoMismatch, "pull request belongs to a different repository than the one linked to this project");
        }
        var wi = await integrations.GetWiByIdAsync(sync.WorkspaceIntegrationId, ct);
        if (wi?.InstallationId is not { } inst)
        {
            throw new ServiceException<IntError>(IntError.NotFound, "integration not found");
        }
        var client = await GitHubClientAsync(ct) ?? throw new ServiceException<IntError>(IntError.AppNotConfigured, "github app is not configured");
        GhPullRequest pr;
        try
        {
            pr = await client.GetPullRequestAsync(inst, owner, repoName, number, ct);
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            throw new ServiceException<IntError>(IntError.Upstream, e.Message);
        }
        return await github.UpsertLinkAsync(new GithubIssueSyncRow
        {
            RepoIssueId = pr.Number,
            GithubIssueId = pr.Id,
            IssueUrl = pr.HtmlUrl,
            IssueId = issueId,
            RepositorySyncId = sync.Id,
            ProjectId = sync.ProjectId,
            WorkspaceId = sync.WorkspaceId,
            Kind = "pull_request",
            State = pr.EffectiveState(),
            Title = pr.Title,
            Draft = pr.Draft,
            MergedAt = pr.MergedAt,
            ClosedAt = pr.ClosedAt,
            AuthorLogin = pr.User.Login,
            BaseBranch = pr.Base.Ref,
            HeadBranch = pr.Head.Ref,
            DetectionSource = "manual",
            CreatedById = userId,
        }, ct);
    }

    /// <summary>Gỡ một liên kết GitHub khỏi issue.</summary>
    public async Task DeleteLinkAsync(string slug, Guid projectId, Guid issueId, Guid linkId, Guid userId, CancellationToken ct)
    {
        await EnsureIssueAccessAsync(slug, projectId, issueId, userId, ct);
        var link = await github.GetLinkAsync(linkId, ct);
        if (link is null || link.IssueId != issueId || link.ProjectId != projectId)
        {
            throw new ServiceException<IntError>(IntError.IssueLinkNotFound, "pull request link not found");
        }
        await github.DeleteLinkAsync(linkId, ct);
    }

    /// <summary>Lấy tổng hợp pull request cho danh sách issue.</summary>
    public async Task<Dictionary<Guid, IssueSummary>> IssueSummaryAsync(string slug, Guid projectId, IReadOnlyList<Guid> ids, Guid userId, CancellationToken ct)
    {
        var (w, _) = await MemberAsync(slug, userId, ct);
        await EnsureProjectAsync(projectId, w.Id, ct);
        return await github.SummaryForIssuesAsync(projectId, ids, ct);
    }
}
