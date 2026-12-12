using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Devlane.Api.Config;
using Devlane.Api.Data;
using Devlane.Api.Features.Infra;
using Devlane.Api.Features.Instance;
using Devlane.Api.Features.Projects;
using Devlane.Api.Features.WorkspaceExtras;
using Devlane.Api.Models;
using Devlane.Api.Security;

namespace Devlane.Api.Features.Integrations;

// ---------------------------------------------------------------- SMTP settings from instance_settings "email"

/// <summary>Reads the instance "email" section (password decrypted with INSTANCE_ENCRYPTION_KEY). Port of mail.getEmailSettings.</summary>
public sealed class InstanceSmtpSettingsProvider(IInstanceSettings settings) : ISmtpSettingsProvider
{
    public async Task<SmtpSettings?> GetAsync(CancellationToken ct = default)
    {
        var v = await settings.GetAsync("email", ct);
        if (v is null) return null;
        string S(string k) => v[k] is JsonValue j && j.TryGetValue<string>(out var s) ? s.Trim() : "";
        var host = S("host");
        if (host == "") return null;
        var port = 587;
        if (v["port"] is JsonValue pv)
        {
            if (pv.TryGetValue<string>(out var ps) && int.TryParse(ps, out var pn)) port = pn;
            else if (pv.TryGetValue<double>(out var pd)) port = (int)pd;
        }
        var raw = v["password"] is JsonValue pw && pw.TryGetValue<string>(out var pwd) ? pwd : "";
        var password = "";
        if (raw != "")
        {
            try { password = InstanceCrypto.Decrypt(raw); } catch { password = ""; }
            if (raw.StartsWith("enc:", StringComparison.Ordinal) && password == "")
                throw new InvalidOperationException("SMTP password cannot be decrypted: ensure INSTANCE_ENCRYPTION_KEY matches the key used when the password was saved, or open instance email settings and save the SMTP password again");
        }
        return new SmtpSettings { Host = host, Port = port, SenderEmail = S("sender_email"), Security = S("security"), Username = S("username"), Password = password };
    }
}

// ---------------------------------------------------------------- mailers

/// <summary>Enqueues a send_email task; when the broker is unavailable the mail is sent directly instead.</summary>
internal static class MailDelivery
{
    public static async Task SendAsync(IQueuePublisher queue, IMailSender mail, SendEmailPayload p, bool direct, CancellationToken ct)
    {
        if (queue.Enabled && await queue.PublishSendEmailAsync(p, ct)) return;
        if (direct) await mail.SendAsync(p.To, p.Subject, p.Body, ct);
    }
}

public sealed class QueueInviteMailer(IQueuePublisher queue, IMailSender mail, AppConfig cfg, ILogger<QueueInviteMailer> log) : IInviteMailer
{
    public async Task SendWorkspaceInviteAsync(WorkspaceInvite invite, Workspace workspace, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(cfg.AppBaseUrl)) return; // Go: only when the base URL is configured
        var link = cfg.AppBaseUrl.TrimEnd('/') + "/invite?token=" + invite.Token;
        var name = string.IsNullOrEmpty(workspace.Name) ? workspace.Slug : workspace.Name;
        var p = new SendEmailPayload
        {
            To = invite.Email,
            Subject = $"You're invited to join {name} on Devlane",
            Body = $"You have been invited to join the workspace \"{name}\" on Devlane.\n\nAccept your invitation by visiting:\n{link}\n\nIf you don't have an account yet, you can sign up at the same link.\n",
            Kind = "workspace_invite",
            InviteUrl = link,
            Extra = new Dictionary<string, string> { ["workspace_slug"] = workspace.Slug, ["invite_id"] = invite.Id.ToString() },
        };
        if (queue.Enabled && await queue.PublishSendEmailAsync(p, ct)) return;
        // Broker down: best-effort direct send without blocking the request.
        _ = Task.Run(async () =>
        {
            try { await mail.SendAsync(p.To, p.Subject, p.Body); }
            catch (Exception e) { MailLog.Failed(log, p.To, p.Subject, p.InviteUrl, e); }
        });
    }
}

public sealed class QueueUserMailer(IQueuePublisher queue, IMailSender mail) : IUserMailer
{
    public Task SendEmailChangeCodeAsync(string toEmail, string code, Guid userId, CancellationToken ct = default) =>
        MailDelivery.SendAsync(queue, mail, new SendEmailPayload
        {
            To = toEmail,
            Subject = "Confirm your new Devlane email",
            Body = $"Use this code to confirm your new Devlane email address: {code}\n\nThis code expires in 15 minutes. If you did not request it, you can ignore this email.\n",
            Kind = "email_change",
            Extra = new Dictionary<string, string> { ["user_id"] = userId.ToString() },
        }, direct: true, ct);
}

// ---------------------------------------------------------------- webhook_logs sink + publisher

public sealed class DbWebhookLogSink(IDbConnectionFactory db) : IWebhookLogSink
{
    public async Task WriteAsync(WebhookDeliveryRecord r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO webhook_logs (id, webhook_id, workspace_id, event_type, request_method, request_headers, request_body, response_status,
                    response_headers, response_body, retry_count)
              VALUES (:p_id, :p_wh, :p_ws, :p_event, 'POST', :p_rh, :p_rb, :p_status, :p_resph, :p_respb, :p_retry)",
            new
            {
                p_id = Guid.NewGuid().ToString(), p_wh = r.WebhookId, p_ws = r.WorkspaceId, p_event = r.EventType, p_rh = new ClobParam(r.RequestHeaders),
                p_rb = new ClobParam(r.RequestBody), p_status = new ClobParam(r.ResponseStatus), p_resph = new ClobParam(r.ResponseHeaders),
                p_respb = new ClobParam(r.ResponseBody), p_retry = r.RetryCount,
            });
    }
}

/// <summary>Other features call this when an entity changes (Go WebhookService.Dispatch). Best effort: never throws.</summary>
public interface IWebhookPublisher
{
    /// <param name="eventName">project | issue | module | cycle | issue_comment (anything else is ignored).</param>
    Task DispatchAsync(Guid workspaceId, string eventName, Dictionary<string, object?> payload, CancellationToken ct = default);
}

public sealed class WebhookPublisher(IDbConnectionFactory db, IQueuePublisher queue, IWebhookDispatcher dispatcher, ILogger<WebhookPublisher> log) : IWebhookPublisher
{
    // Whitelist doubles as the safe column name for the dynamic filter below.
    private static readonly HashSet<string> Events = ["project", "issue", "module", "cycle", "issue_comment"];

    private sealed class Hook { public string Id { get; set; } = ""; public string Url { get; set; } = ""; public string? SecretKey { get; set; } }

    public async Task DispatchAsync(Guid workspaceId, string eventName, Dictionary<string, object?> payload, CancellationToken ct = default)
    {
        if (!Events.Contains(eventName)) return;
        try
        {
            List<Hook> hooks;
            using (var c = await db.OpenAsync(ct))
                hooks = (await c.QueryAsync<Hook>(
                    $"SELECT id, url, secret_key FROM webhooks WHERE workspace_id = :p_ws AND deleted_at IS NULL AND is_active = 1 AND {eventName} = 1",
                    new { p_ws = workspaceId.ToString() })).AsList();
            foreach (var h in hooks)
            {
                var p = new WebhookPayload
                {
                    WebhookId = h.Id, WorkspaceId = workspaceId.ToString(), Url = h.Url, Secret = h.SecretKey, Event = eventName, Payload = payload,
                };
                if (queue.Enabled && await queue.PublishWebhookAsync(p, ct)) continue;
                _ = Task.Run(async () =>
                {
                    try { await dispatcher.DeliverAsync(p); }
                    catch (Exception e) { log.LogWarning("webhook direct delivery failed: {Error}", e.Message); }
                });
            }
        }
        catch (Exception e) when (e is not OperationCanceledException) { log.LogWarning("webhook dispatch failed event={Event}: {Error}", eventName, e.Message); }
    }
}

// ---------------------------------------------------------------- Slack queue handler (port of queue.HandleSlackPost)

public sealed class SlackPostQueueHandler(IntegrationStore integrations, ILogger<SlackPostQueueHandler> log) : IQueueHandler
{
    private static readonly HttpClient Http = new();
    public string Queue => Queues.Slack;

    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskSlackPost) return;
        var p = doc.RootElement.GetProperty("payload").Deserialize<SlackPostPayload>()!;
        if (!Guid.TryParse(p.WorkspaceIntegrationId, out var wiId)) throw new InvalidOperationException("invalid workspace integration ID");
        var wi = await integrations.GetWiByIdAsync(wiId, ct);
        var raw = wi is null ? null : IJ.Obj(wi.Config)?["bot_token"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        if (wi is null || string.IsNullOrEmpty(raw)) throw new InvalidOperationException("workspace integration not found or has no bot_token");
        string token;
        try { token = InstanceCrypto.Decrypt(raw); } catch { token = ""; }
        if (token == "") throw new InvalidOperationException("failed to decrypt workspace integration bot token");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));
        var payload = new Dictionary<string, object?> { ["channel"] = p.ChannelId, ["text"] = p.Text };
        if (p.Blocks is not null) payload["blocks"] = p.Blocks;
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/chat.postMessage")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await Http.SendAsync(req, cts.Token);
        var result = JsonNode.Parse(await resp.Content.ReadAsStringAsync(cts.Token)) as JsonObject;
        if (result?["ok"]?.GetValue<bool>() != true)
        {
            log.LogError("slack post failed channel={Channel} error={Error}", p.ChannelId, result?["error"]);
            throw new InvalidOperationException("slack chat.postMessage error: " + result?["error"]);
        }
        log.LogInformation("slack post succeeded channel={Channel}", p.ChannelId);
    }
}

// ---------------------------------------------------------------- bridge: Issues feature -> webhook publisher

/// <summary>Fires the "issue" webhook event (Go: IssueService.dispatchIssueWebhook) when the Issues feature raises IssueWebhookAsync.</summary>
public sealed class IssueWebhookBridge(IWebhookPublisher publisher) : Features.Issues.IIssueEvents
{
    public Task IssueWebhookAsync(Features.Issues.Issue issue, string action, CancellationToken ct) =>
        publisher.DispatchAsync(issue.WorkspaceId, "issue", new Dictionary<string, object?>
        {
            ["action"] = action, ["event"] = "issue", ["workspace_id"] = issue.WorkspaceId.ToString(), ["project_id"] = issue.ProjectId.ToString(),
            ["data"] = issue.ToJson(),
        }, ct);
}
