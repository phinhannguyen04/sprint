using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Devlane.Api.Features.Infra;

public sealed class SmtpSettings
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string SenderEmail { get; set; } = "";
    /// <summary>"TLS" (STARTTLS required, default), "SSL" (implicit TLS) or "NONE".</summary>
    public string Security { get; set; } = "TLS";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

/// <summary>
/// Supplies SMTP credentials. TODO: when Features/Instance exposes the instance_settings "email" row
/// (keys host, port, sender_email, security, username, password[encrypted via INSTANCE_ENCRYPTION_KEY]), register a provider
/// that reads it and replace <see cref="EnvSmtpSettingsProvider"/> (register after InfraFeature, or change the TryAdd in InfraFeature).
/// </summary>
public interface ISmtpSettingsProvider
{
    /// <summary>Null/empty Host means "not configured".</summary>
    Task<SmtpSettings?> GetAsync(CancellationToken ct = default);
}

/// <summary>Default provider: SMTP_HOST, SMTP_PORT, SMTP_USER, SMTP_PASSWORD, SMTP_FROM (+ optional SMTP_SECURITY).</summary>
public sealed class EnvSmtpSettingsProvider : ISmtpSettingsProvider
{
    public Task<SmtpSettings?> GetAsync(CancellationToken ct = default)
    {
        string E(string k) => Environment.GetEnvironmentVariable(k)?.Trim() ?? "";
        var host = E("SMTP_HOST");
        if (host == "") return Task.FromResult<SmtpSettings?>(null);
        return Task.FromResult<SmtpSettings?>(new SmtpSettings
        {
            Host = host,
            Port = int.TryParse(E("SMTP_PORT"), out var p) ? p : 587,
            Username = E("SMTP_USER"),
            Password = Environment.GetEnvironmentVariable("SMTP_PASSWORD") ?? "",
            SenderEmail = E("SMTP_FROM"),
            Security = E("SMTP_SECURITY") is { Length: > 0 } s ? s : "TLS",
        });
    }
}

public interface IMailSender
{
    /// <summary>Send using the configured provider; throws when not configured or on failure.</summary>
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
    /// <summary>Send with explicit settings (e.g. "test email" in admin UI) without persisting them.</summary>
    Task SendWithSettingsAsync(SmtpSettings cfg, string to, string subject, string body, CancellationToken ct = default);
}

public static class MailLog
{
    public static void SendAttempt(ILogger log, string to, string subject, string kind, string? inviteUrl) =>
        log.LogInformation("mail send attempt to={To} subject={Subject} kind={Kind} invite_url={InviteUrl}", to, subject, kind, inviteUrl);
    public static void Sent(ILogger log, string to, string subject, string? inviteUrl) =>
        log.LogInformation("mail sent to={To} subject={Subject} invite_url={InviteUrl}", to, subject, inviteUrl);
    public static void Failed(ILogger log, string to, string subject, string? inviteUrl, Exception ex) =>
        log.LogError("mail send failed to={To} subject={Subject} invite_url={InviteUrl} error={Error}", to, subject, inviteUrl, ex.Message);
    public static void Skip(ILogger log, string reason, string to, Exception ex) =>
        log.LogWarning("mail skip reason={Reason} to={To} error={Error}", reason, to, ex.Message);
}

public sealed class SmtpMailSender(ISmtpSettingsProvider settings, ILogger<SmtpMailSender> log) : IMailSender
{
    public static TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(15);

    public async Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        var cfg = await settings.GetAsync(ct);
        if (cfg is null || string.IsNullOrWhiteSpace(cfg.Host))
        {
            var ex = new InvalidOperationException("email host not configured");
            MailLog.Skip(log, "instance email not configured", to, ex);
            throw ex;
        }
        await SendWithSettingsAsync(cfg, to, subject, body, ct);
    }

    public async Task SendWithSettingsAsync(SmtpSettings cfg, string to, string subject, string body, CancellationToken ct = default)
    {
        if (cfg is null) throw new InvalidOperationException("SMTP settings not configured");
        var from = string.IsNullOrWhiteSpace(cfg.SenderEmail) ? cfg.Username : cfg.SenderEmail;
        if (string.IsNullOrWhiteSpace(from))
        {
            MailLog.Skip(log, "sender_email and username empty", to, new InvalidOperationException("sender not set"));
            throw new InvalidOperationException("sender email not configured");
        }
        var fromAddr = ParseAddress(from) ?? throw new InvalidOperationException("invalid sender email");
        var toAddr = ParseAddress(to) ?? throw new InvalidOperationException("invalid recipient email");

        var security = (cfg.Security ?? "").Trim().ToUpperInvariant();
        if (security == "") security = "TLS";
        var opt = security switch
        {
            "TLS" => SecureSocketOptions.StartTls,
            "SSL" => SecureSocketOptions.SslOnConnect,
            "NONE" => SecureSocketOptions.None,
            _ => throw new InvalidOperationException($"unsupported SMTP security setting \"{cfg.Security}\""),
        };

        var msg = new MimeMessage();
        msg.From.Add(fromAddr);
        msg.To.Add(toAddr);
        msg.Subject = Sanitize(subject); // MimeKit RFC2047-encodes; CR/LF stripped against header injection
        msg.Body = new TextPart("plain") { Text = body };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(SendTimeout);
        using var client = new SmtpClient { Timeout = (int)SendTimeout.TotalMilliseconds };
        await client.ConnectAsync(cfg.Host.Trim(), cfg.Port, opt, cts.Token);
        if (!string.IsNullOrWhiteSpace(cfg.Username))
            await client.AuthenticateAsync(cfg.Username.Trim(), cfg.Password, cts.Token);
        await client.SendAsync(msg, cts.Token);
        await client.DisconnectAsync(true, cts.Token);
    }

    private static string Sanitize(string s) => s.Replace("\r", "").Replace("\n", "");

    /// <summary>Parses exactly one mailbox; rejects whitespace/control chars/quotes/delimiters in the address (mirrors Go parseAddress).</summary>
    public static MailboxAddress? ParseAddress(string s)
    {
        if (!MailboxAddress.TryParse(s.Trim(), out var a)) return null;
        foreach (var r in a.Address)
            if (r <= ' ' || r == 0x7f || "<>\"\\(),;".Contains(r)) return null;
        return a;
    }

    public static bool ValidAddress(string s) => ParseAddress(s) is not null;
}

public sealed class NotificationEmailData
{
    public string ReceiverName { get; set; } = "";
    public string ActorName { get; set; } = "";
    public string IssueRef { get; set; } = "";
    public string IssueTitle { get; set; } = "";
    public string IssueUrl { get; set; } = "";
    public string WorkspaceName { get; set; } = "";
    public string CommentPreview { get; set; } = "";
    public string FieldName { get; set; } = "";
    public string OldValue { get; set; } = "";
    public string NewValue { get; set; } = "";
}

/// <summary>Port of Go mail/notification.go. sender: assigned | mentioned | commented | state_changed | subscribed.</summary>
public static class NotificationEmail
{
    public static (string Subject, string Body) Build(string sender, NotificationEmailData d) => (Subject(sender, d), Body(sender, d));

    private static string Subject(string sender, NotificationEmailData d) => sender switch
    {
        "assigned" => $"{d.ActorName} assigned you to {d.IssueRef}",
        "mentioned" => $"{d.ActorName} mentioned you in {d.IssueRef}",
        "commented" => $"{d.ActorName} commented on {d.IssueRef}",
        "state_changed" => d.OldValue != "" && d.NewValue != ""
            ? $"{d.ActorName} moved {d.IssueRef} from {d.OldValue} to {d.NewValue}"
            : $"{d.ActorName} changed the state of {d.IssueRef}",
        "subscribed" => d.FieldName != ""
            ? $"{d.ActorName} updated {d.FieldName} on {d.IssueRef}"
            : $"{d.ActorName} updated {d.IssueRef}",
        _ => $"Update on {d.IssueRef}",
    };

    private static string Body(string sender, NotificationEmailData d)
    {
        var greeting = $"Hi {d.ReceiverName},\n\n";
        var footer = $"\n\nView issue: {d.IssueUrl}\n\nWorkspace: {d.WorkspaceName}\n\n---\nYou're receiving this because you're watching this issue.";
        string FromTo(string msg) =>
            d.OldValue != "" && d.NewValue != "" ? msg + $"\nFrom: {d.OldValue}\nTo: {d.NewValue}"
            : d.NewValue != "" ? msg + $"\nTo: {d.NewValue}" : msg;
        switch (sender)
        {
            case "assigned": return greeting + $"{d.ActorName} assigned you to {d.IssueRef}: {d.IssueTitle}" + footer;
            case "mentioned": return greeting + $"{d.ActorName} mentioned you in {d.IssueRef}: {d.IssueTitle}" + footer;
            case "commented":
                var m = $"{d.ActorName} commented on {d.IssueRef}: {d.IssueTitle}";
                if (d.CommentPreview != "") m += $"\n\nComment preview:\n{d.CommentPreview}";
                return greeting + m + footer;
            case "state_changed":
                return greeting + FromTo($"{d.ActorName} changed the state of {d.IssueRef}: {d.IssueTitle}") + footer;
            case "subscribed":
                var s = d.FieldName != ""
                    ? $"{d.ActorName} updated {d.FieldName} on {d.IssueRef}: {d.IssueTitle}"
                    : $"{d.ActorName} updated {d.IssueRef}: {d.IssueTitle}";
                return greeting + FromTo(s) + footer;
            default: return greeting + $"{d.ActorName} updated {d.IssueRef}: {d.IssueTitle}" + footer;
        }
    }
}
