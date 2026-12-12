using System.Globalization;
using System.Text;
using System.Text.Json;
using Dapper;
using Devlane.Api.Auth;
using Devlane.Api.Config;
using Devlane.Api.Data;
using Devlane.Api.Features.Projects;
using Devlane.Api.Http;
using Devlane.Api.Services;

namespace Devlane.Api.Features.NotificationsAnalytics;

/// <summary>Notifications inbox, workspace/project notification preferences, analytics, SSE events, 1:1 chat and health probes.</summary>
public sealed class NotificationsAnalyticsFeature : IFeature
{
    public void Register(IServiceCollection s, AppConfig cfg)
    {
        s.AddSingleton<Issues.IIssueEvents, IssueNotifications>();
        s.AddSingleton<RealtimeHub>();
        s.AddSingleton<IRealtimeHub>(sp => sp.GetRequiredService<RealtimeHub>());
        s.AddSingleton<NotificationStore>();
        s.AddSingleton<NotifPrefStore>();
        s.AddSingleton<DirectMessageStore>();
        s.AddSingleton<AnalyticsStore>();
        s.AddSingleton<NotificationService>();
        s.AddSingleton<ChatService>();
        s.AddSingleton<AnalyticsService>();
    }

    private static IResult Er(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);

    private static async Task<T?> Body<T>(HttpContext c) where T : class
    {
        try { return await c.Request.ReadFromJsonAsync<T>(c.RequestAborted); }
        catch (Exception e) when (e is JsonException or BadHttpRequestException or InvalidOperationException) { return null; }
    }

    private static async Task<IResult> Run(HttpContext c, Func<Task<IResult>> action, string failMsg, Func<Exception, IResult?>? map = null)
    {
        try { return await action(); }
        catch (OperationCanceledException) { throw; }
        catch (Exception e)
        {
            var r = map?.Invoke(e);
            if (r is null) c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("NotificationsAnalytics").LogError(e, "{Msg}", failMsg);
            return r ?? Er(500, failMsg);
        }
    }

    private static IResult? Notif404(Exception e) => e is NotifException { Code: NotifError.Forbidden } ? Er(404, "Not found") : null;

    private static IResult? ChatMap(Exception e) => e is not NotifException x ? null : x.Code switch
    {
        NotifError.ChatForbidden => Er(404, "Not found"),
        NotifError.ChatEmpty => Er(400, "message is empty"),
        NotifError.ChatTooLong => Er(400, "message is too long"),
        NotifError.ChatSelf => Er(400, "cannot message yourself"),
        _ => null,
    };

    private static IResult? AnalyticsMap(Exception e, bool project) => e switch
    {
        WorkspaceException { Code: WsError.Forbidden } => Er(403, "Forbidden"),
        WorkspaceException { Code: WsError.NotFound } => Er(404, "Workspace not found"),
        ProjectException { Code: ProjectError.Forbidden } => Er(403, "Forbidden"),
        ProjectException { Code: ProjectError.NotFound } => Er(404, "Project not found"),
        _ => null,
    };

    private static IResult Invalid(string detail) => Results.Json(new { error = "Invalid request", detail }, statusCode: 400);

    private static string CsvField(string? v)
    {
        v ??= "";
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r') v = "'" + v;
        bool quote = v != "" && (v == "\\." || v.Contains(',') || v.Contains('"') || v.Contains('\r') || v.Contains('\n') || v[0] == ' ');
        return quote ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    private static IResult Csv(string filename, string idHeader, List<ExportRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append(idHeader).Append(",Title,State,Priority,Assignee,Labels\n");
        foreach (var r in rows)
            sb.Append(r.Id).Append(',').Append(CsvField(r.Name)).Append(',').Append(CsvField(r.State)).Append(',')
              .Append(CsvField(r.Priority)).Append(',').Append(CsvField(r.Assignee)).Append(',').Append(CsvField(r.Labels)).Append('\n');
        return new CsvResult(filename, sb.ToString());
    }

    private sealed class CsvResult(string filename, string content) : IResult
    {
        public async Task ExecuteAsync(HttpContext c)
        {
            c.Response.Headers["Content-Disposition"] = $"attachment; filename=\"{filename}\"";
            c.Response.ContentType = "text/csv";
            await c.Response.WriteAsync(content, c.RequestAborted);
        }
    }

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        // ---- health (no auth) ----
        root.MapGet("/health", () => Results.Json(new { status = "ok" })).AllowAnonymous();
        root.MapGet("/ready", async (IDbConnectionFactory db, HttpContext c) =>
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted);
                cts.CancelAfter(TimeSpan.FromSeconds(2));
                using var conn = await db.OpenAsync(cts.Token);
                await conn.ExecuteScalarAsync<int>("SELECT 1 FROM dual");
                return Results.Json(new { status = "ready" });
            }
            catch (Exception)
            {
                return Results.Json(new { status = "not_ready" }, statusCode: 503);
            }
        }).AllowAnonymous();

        // ---- notifications ----
        api.MapGet("/workspaces/{slug}/notifications/", (string slug, HttpContext c, NotificationService s) => Run(c, async () =>
        {
            var q = c.Request.Query;
            var o = new NotifListOpts { UnreadOnly = q["unread_only"] == "true", MentionsOnly = q["mentions"] == "true" };
            switch ((string?)q["archived"])
            {
                case "true": o.Archived = true; o.IncludeSnoozed = true; break;
                case "all": o.IncludeArchived = true; o.IncludeSnoozed = true; break;
            }
            return Results.Ok((await s.ListAsync(slug, c.Me().Id, o, c.RequestAborted)).Select(n => n.ToJson()));
        }, "Failed to list notifications", Notif404));

        api.MapGet("/workspaces/{slug}/notifications/unread-count/", (string slug, HttpContext c, NotificationService s) => Run(c, async () =>
        {
            var (t, m) = await s.UnreadCountAsync(slug, c.Me().Id, c.RequestAborted);
            return Results.Ok(new { total = t, mentions = m });
        }, "Failed to count notifications", Notif404));

        api.MapPost("/workspaces/{slug}/notifications/mark-all-read/", (string slug, HttpContext c, NotificationService s) => Run(c, async () =>
        {
            await s.MarkAllReadAsync(slug, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to mark all read", Notif404));

        void Op(string method, string path, string fail, Func<NotificationService, Guid, Guid, CancellationToken, Task> act) =>
            api.MapMethods(path, [method], (string id, HttpContext c, NotificationService s) =>
            {
                if (!Guid.TryParse(id, out var nid)) return Task.FromResult(Er(400, "Invalid notification ID"));
                return Run(c, async () => { await act(s, nid, c.Me().Id, c.RequestAborted); return Results.NoContent(); }, fail, Notif404);
            });
        Op("POST", "/workspaces/{slug}/notifications/{id}/read/", "Failed to mark read", (s, i, u, t) => s.MarkReadAsync(i, u, t));
        Op("DELETE", "/workspaces/{slug}/notifications/{id}/read/", "Failed to mark unread", (s, i, u, t) => s.MarkUnreadAsync(i, u, t));
        Op("POST", "/workspaces/{slug}/notifications/{id}/archive/", "Failed to archive", (s, i, u, t) => s.ArchiveAsync(i, u, t));
        Op("DELETE", "/workspaces/{slug}/notifications/{id}/archive/", "Failed to unarchive", (s, i, u, t) => s.UnarchiveAsync(i, u, t));
        Op("DELETE", "/workspaces/{slug}/notifications/{id}/snooze/", "Failed to unsnooze", (s, i, u, t) => s.UnsnoozeAsync(i, u, t));

        api.MapPost("/workspaces/{slug}/notifications/{id}/snooze/", async (string id, HttpContext c, NotificationService s) =>
        {
            if (!Guid.TryParse(id, out var nid)) return Er(400, "Invalid notification ID");
            var b = await Body<SnoozeBody>(c);
            if (b?.Until is not { } until || until.Year <= 1) return Er(400, "Invalid request");
            return await Run(c, async () =>
            {
                await s.SnoozeAsync(nid, c.Me().Id, until.UtcDateTime, c.RequestAborted);
                return Results.NoContent();
            }, "Failed to snooze", e => e switch
            {
                NotifException { Code: NotifError.Forbidden } => Er(404, "Not found"),
                NotifException { Code: NotifError.InvalidSnooze } => Er(400, "Snooze time must be in the future"),
                _ => null,
            });
        });

        // ---- workspace / project notification preferences ----
        api.MapGet("/workspaces/{slug}/notification-preferences/", (string slug, HttpContext c, WorkspaceService w, NotifPrefStore p) => Run(c, async () =>
        {
            var wsId = await WorkspaceForMember(w, slug, c);
            return Results.Ok((await p.ResolveAsync(c.Me().Id, wsId, null, c.RequestAborted) ?? new NotifPref()).ToJson());
        }, "Failed to load preferences", WsPrefMap));

        api.MapPut("/workspaces/{slug}/notification-preferences/", async (string slug, HttpContext c, WorkspaceService w, NotifPrefStore p) =>
        {
            return await Run(c, async () =>
            {
                var wsId = await WorkspaceForMember(w, slug, c);
                var body = await Body<NotifPrefBody>(c);
                if (body is null) return Invalid("invalid body");
                var me = c.Me().Id;
                var pref = await p.ResolveAsync(me, wsId, null, c.RequestAborted) ?? new NotifPref();
                body.ApplyTo(pref);
                await p.UpsertScopedAsync(me, wsId, null, pref, c.RequestAborted);
                return Results.Ok(pref.ToJson());
            }, "Failed to save preferences", WsPrefMap);
        });

        api.MapGet("/workspaces/{slug}/projects/{projectId}/notification-preferences/",
            (string slug, string projectId, HttpContext c, ProjectService ps, NotifPrefStore p) =>
            {
                if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Er(400, "Invalid project ID"));
                return Run(c, async () =>
                {
                    var a = await ps.GetWithRoleAsync(slug, pid, c.Me().Id, c.RequestAborted);
                    return Results.Ok((await p.ResolveAsync(c.Me().Id, a.Workspace.Id, pid, c.RequestAborted) ?? new NotifPref()).ToJson());
                }, "Failed to load preferences", ProjPrefMap);
            });

        api.MapPut("/workspaces/{slug}/projects/{projectId}/notification-preferences/",
            async (string slug, string projectId, HttpContext c, ProjectService ps, NotifPrefStore p) =>
            {
                if (!Guid.TryParse(projectId, out var pid)) return Er(400, "Invalid project ID");
                return await Run(c, async () =>
                {
                    var me = c.Me().Id;
                    var a = await ps.GetWithRoleAsync(slug, pid, me, c.RequestAborted);
                    var body = await Body<NotifPrefBody>(c);
                    if (body is null) return Invalid("invalid body");
                    var pref = await p.ResolveAsync(me, a.Workspace.Id, pid, c.RequestAborted) ?? new NotifPref();
                    body.ApplyTo(pref);
                    await p.UpsertScopedAsync(me, a.Workspace.Id, pid, pref, c.RequestAborted);
                    return Results.Ok(pref.ToJson());
                }, "Failed to save preferences", ProjPrefMap);
            });

        // ---- analytics ----
        api.MapGet("/workspaces/{slug}/analytics/", (string slug, HttpContext c, AnalyticsService s) => Run(c, async () =>
            Results.Ok((await s.WorkspaceAsync(slug, c.Me().Id, c.RequestAborted)).ToJson()), "Internal server error", e => AnalyticsMap(e, false)));

        api.MapGet("/workspaces/{slug}/analytics/export/", (string slug, HttpContext c, AnalyticsService s) => Run(c, async () =>
        {
            var rows = await s.ExportWorkspaceAsync(slug, c.Me().Id, c.RequestAborted);
            var safe = slug.Replace("\"", "").Replace("\n", "").Replace("\r", "");
            return Csv($"workspace-{safe}-analytics-{DateTime.Now:yyyy-MM-dd}.csv", "Issue ID", rows);
        }, "Failed to fetch workspace data", e => AnalyticsMap(e, false)));

        api.MapGet("/workspaces/{slug}/projects/{projectId}/analytics/", (string slug, string projectId, HttpContext c, AnalyticsService s) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Er(400, "invalid project ID"));
            return Run(c, async () => Results.Ok((await s.ProjectAsync(slug, pid, c.Me().Id, c.RequestAborted)).ToJson()),
                "Internal server error", e => AnalyticsMap(e, true));
        });

        api.MapGet("/workspaces/{slug}/projects/{projectId}/analytics/export/", (string slug, string projectId, HttpContext c, AnalyticsService s) =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Task.FromResult(Er(400, "invalid project ID"));
            return Run(c, async () =>
            {
                var rows = await s.ExportProjectAsync(slug, pid, c.Me().Id, c.RequestAborted);
                return Csv($"project-{pid}-analytics-{DateTime.Now:yyyy-MM-dd}.csv", "Project Issue ID", rows);
            }, "Failed to fetch project data", e => AnalyticsMap(e, true));
        });

        // ---- realtime (SSE) ----
        api.MapGet("/events/", async (HttpContext c, IRealtimeHub hub) =>
        {
            var h = c.Response.Headers;
            h.ContentType = "text/event-stream"; h.CacheControl = "no-cache"; h["X-Accel-Buffering"] = "no";
            using var sub = hub.Subscribe(c.Me().Id);
            var ct = c.RequestAborted;
            async Task<bool> Write(string s)
            {
                try { await c.Response.WriteAsync(s, ct); await c.Response.Body.FlushAsync(ct); return true; }
                catch (Exception) { return false; }
            }
            if (!await Write("retry: 3000\n: connected\n\n")) return;
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));
            var read = sub.Reader.WaitToReadAsync(ct).AsTask();
            var tick = timer.WaitForNextTickAsync(ct).AsTask();
            while (!ct.IsCancellationRequested)
            {
                Task done;
                try { done = await Task.WhenAny(read, tick); } catch (Exception) { return; }
                if (done == read)
                {
                    bool more;
                    try { more = await read; } catch (Exception) { return; }
                    if (!more) return;
                    while (sub.Reader.TryRead(out var e))
                        if (!await Write("event: " + e.Type + "\ndata: " + JsonSerializer.Serialize(e.ToJson()) + "\n\n")) return;
                    read = sub.Reader.WaitToReadAsync(ct).AsTask();
                }
                else
                {
                    bool ok;
                    try { ok = await tick; } catch (Exception) { return; }
                    if (!ok || !await Write(": ping\n\n")) return;
                    tick = timer.WaitForNextTickAsync(ct).AsTask();
                }
            }
        });

        // ---- chat ----
        api.MapGet("/workspaces/{slug}/chat/conversations/", (string slug, HttpContext c, ChatService s) => Run(c, async () =>
            Results.Ok((await s.ConversationsAsync(slug, c.Me().Id, c.RequestAborted)).Select(x => x.ToJson())), "Failed to list conversations", ChatMap));

        api.MapGet("/workspaces/{slug}/chat/unread-count/", (string slug, HttpContext c, ChatService s) => Run(c, async () =>
            Results.Ok(new { total = await s.UnreadCountAsync(slug, c.Me().Id, c.RequestAborted) }), "Failed to count messages", ChatMap));

        api.MapGet("/workspaces/{slug}/chat/{userId}/messages/", (string slug, string userId, HttpContext c, ChatService s) =>
        {
            if (!Guid.TryParse(userId, out var peer)) return Task.FromResult(Er(400, "Invalid user id"));
            DateTime? after = null;
            var a = (string?)c.Request.Query["after"];
            if (!string.IsNullOrEmpty(a))
            {
                if (!DateTimeOffset.TryParse(a, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) || !a.Contains('T'))
                    return Task.FromResult(Er(400, "Invalid after"));
                after = t.UtcDateTime;
            }
            return Run(c, async () => Results.Ok((await s.MessagesAsync(slug, c.Me().Id, peer, after, c.RequestAborted)).Select(m => m.ToJson())),
                "Failed to load messages", ChatMap);
        });

        api.MapPost("/workspaces/{slug}/chat/{userId}/messages/", async (string slug, string userId, HttpContext c, ChatService s) =>
        {
            if (!Guid.TryParse(userId, out var peer)) return Er(400, "Invalid user id");
            var b = await Body<ChatBody>(c);
            if (b is null) return Er(400, "Invalid request");
            return await Run(c, async () => Results.Json((await s.SendAsync(slug, c.Me().Id, peer, b.Body ?? "", c.RequestAborted)).ToJson(), statusCode: 201),
                "Failed to send message", ChatMap);
        });
    }

    public sealed record SnoozeBody(DateTimeOffset? Until);
    public sealed record ChatBody(string? Body);

    private static async Task<Guid> WorkspaceForMember(WorkspaceService w, string slug, HttpContext c) =>
        (await w.GetWithRoleAsync(slug, c.Me().Id, c.RequestAborted)).Workspace.Id;

    private static IResult? WsPrefMap(Exception e) => e is WorkspaceException ? Er(404, "Workspace not found") : null;
    private static IResult? ProjPrefMap(Exception e) => e is ProjectException ? Er(404, "Project not found") : null;
}
