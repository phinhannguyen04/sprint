using Devlane.Application.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Devlane.Infrastructure.Email;

public sealed class SmtpMailSender(ISmtpSettingsProvider settings, ILogger<SmtpMailSender> log) : IMailSender
{
    public static TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task SendWithSettingsAsync(SmtpSettings cfg, string to, string subject, string body, CancellationToken ct = default)
    {
        if (cfg is null)
        {
            throw new InvalidOperationException("SMTP settings not configured");
        }
        var from = string.IsNullOrWhiteSpace(cfg.SenderEmail) ? cfg.Username : cfg.SenderEmail;
        if (string.IsNullOrWhiteSpace(from))
        {
            MailLog.Skip(log, "sender_email and username empty", to, new InvalidOperationException("sender not set"));
            throw new InvalidOperationException("sender email not configured");
        }
        var fromAddr = ParseAddress(from) ?? throw new InvalidOperationException("invalid sender email");
        var toAddr = ParseAddress(to) ?? throw new InvalidOperationException("invalid recipient email");

        var security = (cfg.Security ?? "").Trim().ToUpperInvariant();
        if (security == "")
        {
            security = "TLS";
        }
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
        {
            await client.AuthenticateAsync(cfg.Username.Trim(), cfg.Password, cts.Token);
        }
        await client.SendAsync(msg, cts.Token);
        await client.DisconnectAsync(true, cts.Token);
    }

    /// <summary>Bỏ ký tự xuống dòng để chống chèn header email.</summary>
    private static string Sanitize(string s) => s.Replace("\r", "").Replace("\n", "");

    /// <summary>Parses exactly one mailbox; rejects whitespace/control chars/quotes/delimiters in the address (mirrors Go parseAddress).</summary>
    public static MailboxAddress? ParseAddress(string s)
    {
        if (!MailboxAddress.TryParse(s.Trim(), out var a))
        {
            return null;
        }
        foreach (var r in a.Address)
        {
            if (r <= ' ' || r == 0x7f || "<>\"\\(),;".Contains(r))
            {
                return null;
            }
        }
        return a;
    }

    /// <summary>Kiểm tra địa chỉ email hợp lệ.</summary>
    public static bool ValidAddress(string s) => ParseAddress(s) is not null;
}
