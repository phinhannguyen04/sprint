namespace Devlane.Application.Webhooks;

/// <summary>Hook for the Webhooks feature to persist webhook_logs rows (Go writeWebhookLog). Default is a no-op; register your own to replace it.</summary>
public interface IWebhookLogSink
{
    /// <summary>Ghi nhật ký một lần gửi webhook.</summary>
    Task WriteAsync(WebhookDeliveryRecord record, CancellationToken ct);
}
