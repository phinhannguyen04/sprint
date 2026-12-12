using Devlane.Application.Messaging;

namespace Devlane.Application.Webhooks;

/// <summary>Delivers one webhook (sign, POST with retries, record). Called by the queue consumer; other features may also call it directly when the broker is disabled.</summary>
public interface IWebhookDispatcher
{
    /// <summary>Gửi một webhook có chữ ký, thử lại khi thất bại và ghi nhật ký.</summary>
    Task DeliverAsync(WebhookPayload p, CancellationToken ct = default);
}
