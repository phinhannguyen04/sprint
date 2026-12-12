using Devlane.Application.Common.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Devlane.Infrastructure.Email;

public sealed class SmtpTester : ISmtpTester
{
    /// <inheritdoc />
    public async Task SendTestAsync(string host, int port, string security, string? username, string? password, string sender, string recipient, CancellationToken ct)
    {
        var msg = new MimeMessage();
        msg.From.Add(MailboxAddress.Parse(sender));
        msg.To.Add(MailboxAddress.Parse(recipient));
        msg.Subject = "Devlane SMTP test email";
        msg.Body = new TextPart("plain") { Text = "This is a test email from Devlane. Your SMTP settings are working." };
        using var smtp = new SmtpClient { Timeout = 15000 };
        var opt = security switch { "SSL" => SecureSocketOptions.SslOnConnect, "TLS" => SecureSocketOptions.StartTls, _ => SecureSocketOptions.None };
        await smtp.ConnectAsync(host, port, opt, ct);
        if (!string.IsNullOrWhiteSpace(username))
        {
            await smtp.AuthenticateAsync(username.Trim(), password ?? "", ct);
        }
        await smtp.SendAsync(new MailKit.SendRequest(msg), ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
