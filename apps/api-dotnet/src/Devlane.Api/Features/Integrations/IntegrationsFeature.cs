using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Config;
using Devlane.Api.Features.Infra;
using Devlane.Api.Features.Instance;
using Devlane.Api.Features.Projects;
using Devlane.Api.Features.WorkspaceExtras;
using Devlane.Api.Http;
using Devlane.Api.Services;

namespace Devlane.Api.Features.Integrations;

/// <summary>
/// Integrations (GitHub App, Slack), CSV importer, workspace exports and the wiring leftovers (real mailers, instance-backed SMTP settings,
/// webhook_logs sink and the <see cref="IWebhookPublisher"/> other features call on entity changes).
/// </summary>
public sealed class IntegrationsFeature : IFeature
{
    public void Register(IServiceCollection s, AppConfig cfg)
    {
        s.AddSingleton<IntegrationStore>();
        s.AddSingleton<GithubStore>();
        s.AddSingleton<SlackLinkStore>();
        s.AddSingleton<ImportExportStore>();
        s.AddSingleton<IssueTouchStore>();
        s.AddSingleton<IntegrationService>();
        s.AddSingleton<GithubEventService>();
        s.AddSingleton<ImportIssueWriter>();
        s.AddSingleton<ImporterService>();
        s.AddSingleton<ExportService>();
        s.AddSingleton<IWebhookPublisher, WebhookPublisher>();
        s.AddSingleton<Features.Issues.IIssueEvents, IssueWebhookBridge>();
        s.AddSingleton<IQueueHandler, ImportQueueHandler>();
        s.AddSingleton<IQueueHandler, SlackPostQueueHandler>();

        // Real implementations replacing the no-op / env defaults (plain AddSingleton: the last registration wins).
        s.AddSingleton<ISmtpSettingsProvider, InstanceSmtpSettingsProvider>();
        s.AddSingleton<IInviteMailer, QueueInviteMailer>();
        s.AddSingleton<IUserMailer, QueueUserMailer>();
        s.AddSingleton<IWebhookLogSink, DbWebhookLogSink>();
    }

    private static IResult Err(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);
    private static IResult Bad(string detail) => Results.Json(new { error = "Invalid request", detail }, statusCode: 400);

    private static bool IsSecure(HttpContext c) =>
        c.Request.IsHttps || string.Equals(c.Request.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase);

    private static CookieOptions Cookie(HttpContext c, int maxAgeSeconds) => new()
    {
        Path = "/", MaxAge = TimeSpan.FromSeconds(maxAgeSeconds), HttpOnly = true, Secure = IsSecure(c), SameSite = SameSiteMode.Lax,
    };

    private static string NewState(string slug) => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() + ":" + slug;

    private static string Q(string s) => Uri.EscapeDataString(s).Replace("%20", "+");

    private static async Task<JsonObject?> ReadObject(HttpContext c)
    {
        try { return await c.Request.ReadFromJsonAsync<JsonObject>(c.RequestAborted); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException) { return null; }
    }

    private static IResult MapError(IntegrationException e) => e.Code switch
    {
        IntError.NotFound or IntError.RepoSyncNotFound or IntError.IssueLinkNotFound => Err(404, "Not found"),
        IntError.AlreadyInstalled or IntError.RepoSyncExists => Err(409, e.Message),
        IntError.InvalidPrUrl or IntError.PrRepoMismatch or IntError.BadRequest => Err(400, e.Message),
        IntError.AppNotConfigured => Err(503, e.Message),
        IntError.InstallationFetch => Err(502, e.Message),
        IntError.Workspace or IntError.Project => Err(404, "Workspace or project not found"),
        _ => Results.Json(new { error = "Integration request failed", detail = e.Message }, statusCode: 500),
    };

    private static async Task<IResult> Run(HttpContext c, Func<Task<IResult>> f)
    {
        try { return await f(); }
        catch (IntegrationException e) { return MapError(e); }
        catch (OperationCanceledException) { throw; }
        catch (Exception e)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Integrations").LogError(e, "integration request failed");
            return Results.Json(new { error = "Integration request failed", detail = "internal error" }, statusCode: 500);
        }
    }

    private static IResult Redirect(AppConfig cfg, string slug, string provider, string errMsg)
    {
        var target = cfg.AppBaseUrl.TrimEnd('/');
        target += slug != "" ? "/" + Uri.EscapeDataString(slug) + "/settings" : "/";
        target += "?" + (errMsg != "" ? "error=" + Q(errMsg) : "connected=" + Q(provider)) + "&section=integrations";
        return Results.Redirect(target, permanent: false, preserveMethod: true);
    }

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        // ---- generic ----
        api.MapGet("/integrations/", (IntegrationService s, HttpContext c) => Run(c, async () =>
            Results.Ok((await s.ListAvailableAsync(c.RequestAborted)).Select(i => i.ToJson()).ToList())));

        api.MapGet("/workspaces/{slug}/integrations/", (string slug, IntegrationService s, HttpContext c) => Run(c, async () =>
            Results.Ok((await s.ListInstalledAsync(slug, c.Me().Id, c.RequestAborted)).Select(i => i.ToJson()).ToList())));

        api.MapDelete("/workspaces/{slug}/integrations/{provider}/", (string slug, string provider, IntegrationService s, HttpContext c) => Run(c, async () =>
        {
            await s.UninstallAsync(slug, provider.ToLowerInvariant(), c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }));

        // ---- Slack channel links ----
        api.MapGet("/workspaces/{slug}/integrations/slack/channels/", (string slug, IntegrationService s, HttpContext c) => Run(c, async () =>
            Results.Ok((await s.SlackListChannelsAsync(slug, c.Me().Id, c.RequestAborted)).Select(x => new { id = x.Id, name = x.Name }).ToList())));

        api.MapGet("/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/", (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project ID"));
            return Run(c, async () =>
            {
                var l = await s.SlackGetChannelAsync(slug, pid, c.Me().Id, c.RequestAborted);
                return l is null ? Results.Text("null", "application/json") : Results.Ok(l.ToJson());
            });
        });

        api.MapPost("/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/", async (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var b = await ReadObject(c);
            if (b is null) return Err(400, "Invalid request payload");
            string? Str(string k) => b[k] is JsonValue v && v.TryGetValue<string>(out var x) ? x : null;
            return await Run(c, async () => Results.Json((await s.SlackLinkChannelAsync(slug, pid, c.Me().Id, Str("channel_id") ?? "", Str("channel_name") ?? "", c.RequestAborted)).ToJson(), statusCode: 201));
        });

        api.MapPatch("/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/", async (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var b = await ReadObject(c);
            if (b is null) return Err(400, "Invalid request payload");
            if (b["events"] is not null and not JsonObject) return Err(400, "Invalid request payload");
            return await Run(c, async () => Results.Ok((await s.SlackUpdateChannelAsync(slug, pid, c.Me().Id, b["events"] as JsonObject, c.RequestAborted)).ToJson()));
        });

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/", (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project ID"));
            return Run(c, async () => { await s.SlackUnlinkChannelAsync(slug, pid, c.Me().Id, c.RequestAborted); return Results.NoContent(); });
        });

        // ---- GitHub repo sync ----
        api.MapGet("/workspaces/{slug}/integrations/github/repositories/", (string slug, HttpContext c, IntegrationService s) => Run(c, async () =>
        {
            _ = int.TryParse(c.Request.Query["page"], out var page); if (page == 0 && !c.Request.Query.ContainsKey("page")) page = 1;
            _ = int.TryParse(c.Request.Query["per_page"], out var perPage); if (perPage == 0 && !c.Request.Query.ContainsKey("per_page")) perPage = 30;
            var (repos, total) = await s.ListRepositoriesAsync(slug, c.Me().Id, page, perPage, c.RequestAborted);
            return Results.Ok(new Dictionary<string, object?> { ["total_count"] = total, ["page"] = page, ["per_page"] = perPage, ["repositories"] = repos });
        }));

        api.MapGet("/workspaces/{slug}/projects/{projectId}/integrations/github/sync/", (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project id"));
            return Run(c, async () =>
            {
                var (sync, repo) = await s.GetSyncAsync(slug, pid, c.Me().Id, c.RequestAborted);
                return Results.Ok(new Dictionary<string, object?> { ["sync"] = sync.ToJson(), ["repository"] = repo?.ToJson() });
            });
        });

        api.MapPost("/workspaces/{slug}/projects/{projectId}/integrations/github/sync/", async (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project id");
            var b = await ReadObject(c);
            if (b is null) return Bad("invalid JSON body");
            long rid = 0; string owner = "", name = "", url = "";
            try
            {
                if (b["github_repository_id"] is { } r) rid = r.GetValue<long>();
                if (b["owner"] is { } o) owner = o.GetValue<string>();
                if (b["name"] is { } n) name = n.GetValue<string>();
                if (b["url"] is { } u) url = u.GetValue<string>();
            }
            catch (Exception e) when (e is FormatException or InvalidOperationException) { return Bad("json: cannot unmarshal into Go struct field"); }
            if (rid == 0) return Bad("Key: 'githubCreateSyncRequest.GithubRepositoryID' Error:Field validation for 'GithubRepositoryID' failed on the 'required' tag");
            if (owner == "") return Bad("Key: 'githubCreateSyncRequest.Owner' Error:Field validation for 'Owner' failed on the 'required' tag");
            if (name == "") return Bad("Key: 'githubCreateSyncRequest.Name' Error:Field validation for 'Name' failed on the 'required' tag");
            return await Run(c, async () =>
            {
                var (sync, repo) = await s.CreateSyncAsync(slug, pid, c.Me().Id, rid, owner, name, url, c.RequestAborted);
                return Results.Json(new Dictionary<string, object?> { ["sync"] = sync.ToJson(), ["repository"] = repo.ToJson() }, statusCode: 201);
            });
        });

        api.MapPatch("/workspaces/{slug}/projects/{projectId}/integrations/github/sync/", async (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project id");
            var b = await ReadObject(c);
            if (b is null) return Bad("invalid JSON body");
            bool? al = null, ac = null; Guid? ip = null, done = null;
            try
            {
                if (b["auto_link"] is { } a) al = a.GetValue<bool>();
                if (b["auto_close_on_merge"] is { } d) ac = d.GetValue<bool>();
                Guid? St(string k)
                {
                    if (b[k] is not { } n) return null;
                    var v = n.GetValue<string>().Trim();
                    if (v == "") return Guid.Empty;
                    return Guid.TryParse(v, out var g) ? g : null; // invalid ids are ignored, like Go
                }
                ip = St("in_progress_state_id"); done = St("done_state_id");
            }
            catch (Exception e) when (e is FormatException or InvalidOperationException) { return Bad("json: cannot unmarshal into Go struct field"); }
            return await Run(c, async () => Results.Ok((await s.UpdateSyncAsync(slug, pid, c.Me().Id, al, ac, ip, done, c.RequestAborted)).ToJson()));
        });

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/integrations/github/sync/", (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project id"));
            return Run(c, async () => { await s.DeleteSyncAsync(slug, pid, c.Me().Id, c.RequestAborted); return Results.NoContent(); });
        });

        // ---- per-issue PR links ----
        api.MapGet("/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/", (string slug, string projectId, string pk, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project id"));
            if (!Guid.TryParse(pk, out var iid)) return Task.FromResult(Err(400, "Invalid issue id"));
            return Run(c, async () => Results.Ok((await s.ListLinksAsync(slug, pid, iid, c.Me().Id, c.RequestAborted)).Select(l => l.ToJson()).ToList()));
        });

        api.MapPost("/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/", async (string slug, string projectId, string pk, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project id");
            if (!Guid.TryParse(pk, out var iid)) return Err(400, "Invalid issue id");
            var b = await ReadObject(c);
            if (b is null) return Bad("invalid JSON body");
            string url;
            try { url = b["url"] is { } u ? u.GetValue<string>() : ""; }
            catch (Exception e) when (e is FormatException or InvalidOperationException) { return Bad("json: cannot unmarshal into Go struct field"); }
            if (url == "") return Bad("Key: 'githubCreateIssueLinkRequest.URL' Error:Field validation for 'URL' failed on the 'required' tag");
            return await Run(c, async () => Results.Json((await s.CreateLinkFromUrlAsync(slug, pid, iid, c.Me().Id, url, c.RequestAborted)).ToJson(), statusCode: 201));
        });

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/{linkId}/", (string slug, string projectId, string pk, string linkId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project id"));
            if (!Guid.TryParse(pk, out var iid)) return Task.FromResult(Err(400, "Invalid issue id"));
            if (!Guid.TryParse(linkId, out var lid)) return Task.FromResult(Err(400, "Invalid link id"));
            return Run(c, async () => { await s.DeleteLinkAsync(slug, pid, iid, lid, c.Me().Id, c.RequestAborted); return Results.NoContent(); });
        });

        api.MapGet("/workspaces/{slug}/projects/{projectId}/integrations/github/issue-summary/", (string slug, string projectId, IntegrationService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project id"));
            var idsParam = ((string?)c.Request.Query["ids"] ?? "").Trim();
            if (idsParam == "") return Task.FromResult(Results.Ok(new { summary = new Dictionary<string, object?>() }));
            var ids = new List<Guid>();
            foreach (var part in idsParam.Split(','))
            {
                var p = part.Trim();
                if (p == "") continue;
                if (!Guid.TryParse(p, out var g)) return Task.FromResult(Results.Json(new { error = "Invalid id in ids list", detail = p }, statusCode: 400));
                ids.Add(g);
            }
            return Run(c, async () =>
            {
                var o = await s.IssueSummaryAsync(slug, pid, ids, c.Me().Id, c.RequestAborted);
                return Results.Ok(new { summary = o.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value.ToJson()) });
            });
        });

        // ---- importer ----
        api.MapGet("/workspaces/{slug}/projects/{projectId}/importers/", (string slug, string projectId, ImporterService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project ID"));
            return ImportRun(async () => Results.Ok((await s.ListAsync(slug, pid, c.Me().Id, c.RequestAborted)).Select(i => i.ToJson()).ToList()), c);
        });

        api.MapGet("/workspaces/{slug}/projects/{projectId}/importers/{importerId}/", (string slug, string projectId, string importerId, ImporterService s, HttpContext c) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Err(400, "Invalid project ID"));
            if (!Guid.TryParse(importerId, out var id)) return Task.FromResult(Err(400, "Invalid import ID"));
            return ImportRun(async () => Results.Ok((await s.GetAsync(slug, pid, c.Me().Id, id, c.RequestAborted)).ToJson()), c);
        });

        api.MapPost("/workspaces/{slug}/projects/{projectId}/importers/", async (string slug, string projectId, ImporterService s, HttpContext c) =>
        {
            const long maxUpload = 10 << 20;
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            Microsoft.AspNetCore.Http.IFormFile? file = null;
            try
            {
                if (c.Request.HasFormContentType) file = (await c.Request.ReadFormAsync(c.RequestAborted)).Files.GetFile("file");
            }
            catch (Exception e) when (e is InvalidDataException or BadHttpRequestException or IOException) { file = null; }
            if (file is null) return Err(400, "A CSV file is required (field 'file')");
            if (file.Length > maxUpload) return Err(413, "The CSV file is too large");
            string text;
            try
            {
                using var rd = new StreamReader(file.OpenReadStream(), new System.Text.UTF8Encoding(false));
                text = await rd.ReadToEndAsync(c.RequestAborted);
            }
            catch (IOException) { return Err(400, "Could not read the uploaded file"); }
            return await ImportRun(async () =>
                Results.Json((await s.CreateCsvAsync(slug, pid, c.Me().Id, file.FileName, text, c.RequestAborted)).ToJson(), statusCode: 201), c);
        });

        // ---- exports ----
        api.MapPost("/workspaces/{slug}/exports/", async (string slug, ExportService s, HttpContext c) =>
        {
            var b = await ReadObject(c);
            if (b is null) return Bad("invalid JSON body");
            var ids = new List<Guid>(); string? name = null;
            try
            {
                if (b["name"] is { } nn) name = nn.GetValue<string>();
                if (b["project_ids"] is JsonArray arr)
                    foreach (var el in arr)
                    {
                        var sv = el?.GetValue<string>() ?? "";
                        if (!Guid.TryParse(sv, out var g)) return Err(400, "Invalid project ID: " + sv);
                        ids.Add(g);
                    }
                else if (b["project_ids"] is not null) return Bad("json: cannot unmarshal into Go struct field .project_ids of type []string");
            }
            catch (Exception e) when (e is FormatException or InvalidOperationException) { return Bad("json: cannot unmarshal into Go struct field"); }
            try
            {
                var (file, data) = await s.ExportIssuesAsync(slug, c.Me().Id, ids, name, c.RequestAborted);
                c.Response.Headers.ContentDisposition = $"attachment; filename=\"{file}\"";
                return Results.Bytes(data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            }
            catch (ExportException e)
            {
                return e.Code switch
                {
                    ExpError.Workspace or ExpError.ProjectNotFound => Err(404, "Not found"),
                    ExpError.Forbidden => Err(403, "Not a member of this workspace"),
                    _ => Err(400, "Select at least one project to export"),
                };
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Export").LogError(e, "export failed");
                return Err(500, "Failed to generate export");
            }
        });

        api.MapGet("/workspaces/{slug}/exports/", async (string slug, ExportService s, HttpContext c) =>
        {
            try { return Results.Ok(new { exports = (await s.ListHistoryAsync(slug, c.Me().Id, c.RequestAborted)).Select(x => x.ToJson()).ToList() }); }
            catch (ExportException e)
            {
                return e.Code == ExpError.Workspace ? Err(404, "Workspace not found") : Err(403, "Not a member of this workspace");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Export").LogError(e, "list exports failed");
                return Err(500, "Failed to list exports");
            }
        });

        MapRoot(root);
    }

    private static async Task<IResult> ImportRun(Func<Task<IResult>> f, HttpContext c)
    {
        try { return await f(); }
        catch (ImportException e)
        {
            return e.Code switch
            {
                ImpError.Forbidden => Err(403, e.Message),
                ImpError.Workspace or ImpError.NotFound => Err(404, "Not found"),
                _ => Err(400, e.Message),
            };
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Importer").LogError(e, "import failed");
            return Err(500, "Import failed");
        }
    }

    // ---------------------------------------------------------------- /auth/* install flows and the webhook receiver
    private static void MapRoot(IEndpointRouteBuilder root)
    {
        root.MapGet("/auth/github-app/install", async (HttpContext c, IntegrationService s) =>
        {
            var slug = ((string?)c.Request.Query["workspace"] ?? "").Trim();
            if (slug == "") return Err(400, "workspace query param is required");
            var appName = await s.GitHubAppNameAsync(c.RequestAborted);
            if (appName == "") return Err(400, "GitHub App is not configured. Ask an instance admin to set the github_app section.");
            var state = NewState(slug);
            c.Response.Cookies.Append("github_app_state", state, Cookie(c, 600));
            return Results.Redirect("https://github.com/apps/" + Uri.EscapeDataString(appName) + "/installations/new?state=" + Q(state), permanent: false, preserveMethod: true);
        }).RequireAuthorization();

        root.MapGet("/auth/github-app/callback", async (HttpContext c, IntegrationService s, AppConfig cfg, ILoggerFactory lf) =>
        {
            var instStr = (string?)c.Request.Query["installation_id"] ?? "";
            var stateRaw = (string?)c.Request.Query["state"] ?? "";
            c.Request.Cookies.TryGetValue("github_app_state", out var cookieVal);
            ClearCookie(c, "github_app_state");
            if (string.IsNullOrEmpty(cookieVal) || cookieVal != stateRaw) return Redirect(cfg, "", "github", "GitHub App install state mismatch");
            var parts = stateRaw.Split(':', 2);
            if (parts.Length != 2) return Redirect(cfg, "", "github", "Invalid GitHub App install state");
            var slug = parts[1];
            if (!long.TryParse(instStr, out var installationId) || installationId <= 0) return Redirect(cfg, slug, "github", "Missing installation_id from GitHub");
            try { await s.InstallGitHubAsync(slug, c.Me().Id, installationId, c.RequestAborted); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                lf.CreateLogger("Integrations").LogError("github app install failed workspace={Slug} installation_id={Id}: {Error}", slug, installationId, e.Message);
                return Redirect(cfg, slug, "github", "Failed to complete GitHub App install: " + e.Message);
            }
            return Redirect(cfg, slug, "github", "");
        }).RequireAuthorization();

        root.MapGet("/auth/slack/install", async (HttpContext c, IntegrationService s, AppConfig cfg) =>
        {
            var slug = ((string?)c.Request.Query["workspace"] ?? "").Trim();
            if (slug == "") return Err(400, "workspace query param is required");
            var state = NewState(slug);
            c.Response.Cookies.Append("slack_app_state", state, Cookie(c, 600));
            var (clientId, _) = await s.SlackAppAsync(c.RequestAborted);
            if (clientId == "") return Err(400, "Slack App is not configured. Ask an instance admin to set the slack_app section.");
            var redirectUri = cfg.ApiPublicUrl + "/auth/slack/callback";
            // url.Values.Encode() order: sorted by key.
            var url = "https://slack.com/oauth/v2/authorize?client_id=" + Q(clientId) + "&redirect_uri=" + Q(redirectUri) +
                      "&scope=" + Q("chat:write,channels:read,groups:read") + "&state=" + Q(state);
            return Results.Redirect(url); // 302
        }).RequireAuthorization();

        root.MapGet("/auth/slack/callback", async (HttpContext c, IntegrationService s, AppConfig cfg) =>
        {
            var code = (string?)c.Request.Query["code"] ?? "";
            var stateRaw = (string?)c.Request.Query["state"] ?? "";
            c.Request.Cookies.TryGetValue("slack_app_state", out var cookieVal);
            ClearCookie(c, "slack_app_state");
            if (string.IsNullOrEmpty(cookieVal) || cookieVal != stateRaw) return Redirect(cfg, "", "slack", "Slack App install state mismatch");
            var parts = stateRaw.Split(':', 2);
            if (parts.Length != 2) return Redirect(cfg, "", "slack", "Invalid Slack App install state");
            var slug = parts[1];
            var (clientId, secret) = await s.SlackAppAsync(c.RequestAborted);
            string token;
            try { token = await ExchangeSlackAsync(clientId, secret, code, cfg.ApiPublicUrl + "/auth/slack/callback", c.RequestAborted); }
            catch (Exception e) when (e is not OperationCanceledException) { return Redirect(cfg, slug, "slack", "Failed to exchange Slack code: " + e.Message); }
            try { await s.InstallSlackAsync(slug, c.Me().Id, token, c.RequestAborted); }
            catch (Exception e) when (e is not OperationCanceledException) { return Redirect(cfg, slug, "slack", "Failed to save Slack integration: " + e.Message); }
            return Redirect(cfg, slug, "slack", "");
        }).RequireAuthorization();

        // GitHub webhook receiver: public, authenticated by the HMAC signature only.
        Delegate hook = async (HttpContext c, IntegrationService s, GithubEventService ev, ILoggerFactory lf) =>
        {
            const int max = 25 << 20;
            var log = lf.CreateLogger("GitHubWebhook");
            byte[] body;
            try
            {
                using var ms = new MemoryStream();
                var buf = new byte[81920]; int n;
                while ((n = await c.Request.Body.ReadAsync(buf, c.RequestAborted)) > 0)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > max) return Err(413, "Payload too large");
                }
                body = ms.ToArray();
            }
            catch (Exception e) when (e is IOException or BadHttpRequestException) { return Err(400, "Failed to read body"); }

            var secret = await s.GitHubWebhookSecretAsync(c.RequestAborted);
            var sigErr = GitHubSignature.Verify(secret, body, c.Request.Headers["X-Hub-Signature-256"].ToString());
            if (sigErr is not null)
            {
                log.LogWarning("github webhook signature verification failed: {Error} delivery={Delivery}", sigErr, c.Request.Headers["X-GitHub-Delivery"].ToString());
                return Err(401, "Signature verification failed");
            }
            var evt = c.Request.Headers["X-GitHub-Event"].ToString();
            var delivery = c.Request.Headers["X-GitHub-Delivery"].ToString();
            if (evt == "" || delivery == "") return Err(400, "Missing event headers");
            try { await ev.HandleAsync(evt, delivery, body, c.RequestAborted); }
            catch (Exception e) when (e is not OperationCanceledException) { log.LogWarning("github webhook processing error event={Event}: {Error}", evt, e.Message); }
            return Results.Ok(new { ok = true }); // always 200: failures are recorded in github_webhook_events
        };
        // ASP.NET routing ignores the trailing slash, so one registration serves both /webhooks/github and /webhooks/github/.
        root.MapPost("/webhooks/github", hook).AllowAnonymous();
    }

    private static void ClearCookie(HttpContext c, string name) =>
        c.Response.Cookies.Delete(name, new CookieOptions { Path = "/", HttpOnly = true, Secure = IsSecure(c), SameSite = SameSiteMode.Lax });

    private static async Task<string> ExchangeSlackAsync(string clientId, string secret, string code, string redirectUri, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/oauth.v2.access")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = clientId, ["client_secret"] = secret, ["code"] = code, ["redirect_uri"] = redirectUri,
            }),
        };
        req.Headers.TryAddWithoutValidation("Accept", "application/json");
        using var resp = await http.SendAsync(req, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if ((int)resp.StatusCode >= 400) throw new InvalidOperationException("token exchange failed: " + text);
        var o = JsonNode.Parse(text) as JsonObject;
        return o?["access_token"]?.GetValue<string>() ?? "";
    }
}
