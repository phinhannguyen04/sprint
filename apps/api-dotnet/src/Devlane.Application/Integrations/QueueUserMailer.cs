using Devlane.Application.Email;
using Devlane.Application.Instance;
using Devlane.Application.Messaging;

namespace Devlane.Application.Integrations;

public sealed class QueueUserMailer(IQueuePublisher queue, IMailSender mail) : IUserMailer
{
    /// <inheritdoc />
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
