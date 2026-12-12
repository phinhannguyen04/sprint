using System.Text.Json;
using Devlane.Application.Email;
using Devlane.Application.Messaging;

namespace Devlane.Infrastructure.Messaging;

public sealed class EmailQueueHandler(IMailSender mail, ILogger<EmailQueueHandler> log) : IQueueHandler
{
    public string Queue => Queues.Emails;
    /// <inheritdoc />
    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskSendEmail)
        {
            return;
        }
        var p = doc.RootElement.GetProperty("payload").Deserialize<SendEmailPayload>()!;
        MailLog.SendAttempt(log, p.To, p.Subject, p.Kind, p.InviteUrl);
        try
        {
            await mail.SendAsync(p.To, p.Subject, p.Body, ct);
        }
        catch (Exception ex)
        {
            MailLog.Failed(log, p.To, p.Subject, p.InviteUrl, ex);
            throw;
        }
        MailLog.Sent(log, p.To, p.Subject, p.InviteUrl);
    }
}
