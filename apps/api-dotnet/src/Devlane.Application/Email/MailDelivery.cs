using Devlane.Application.Messaging;

namespace Devlane.Application.Email;

/// <summary>Enqueues a send_email task; when the broker is unavailable the mail is sent directly instead.</summary>
public static class MailDelivery
{
    /// <summary>Đưa email vào hàng đợi; nếu không có hàng đợi và được phép thì gửi trực tiếp.</summary>
    public static async Task SendAsync(IQueuePublisher queue, IMailSender mail, SendEmailPayload p, bool direct, CancellationToken ct)
    {
        if (queue.Enabled && await queue.PublishSendEmailAsync(p, ct))
        {
            return;
        }
        if (direct)
        {
            await mail.SendAsync(p.To, p.Subject, p.Body, ct);
        }
    }
}
