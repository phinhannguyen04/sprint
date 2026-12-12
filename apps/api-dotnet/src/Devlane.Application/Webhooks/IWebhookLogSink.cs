namespace Devlane.Application.Webhooks;

/// <summary>Điểm móc để lưu dòng webhook_logs; mặc định không làm gì, đăng ký bản khác để thay.</summary>
public interface IWebhookLogSink
{
    /// <summary>Ghi nhật ký một lần gửi webhook.</summary>
    Task WriteAsync(WebhookDeliveryRecord record, CancellationToken ct);
}
