namespace Devlane.Application.Messaging;

/// <summary>Publishes tasks to RabbitMQ. When the broker is down this is <see cref="NullQueuePublisher"/> (Enabled=false, publishes are dropped and return false).</summary>
public interface IQueuePublisher
{
    bool Enabled { get; }
    /// <summary>Đưa một thông điệp JSON vào hàng đợi.</summary>
    Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default);
    /// <summary>Đưa một tác vụ gửi email vào hàng đợi.</summary>
    Task<bool> PublishSendEmailAsync(SendEmailPayload payload, CancellationToken ct = default);
    /// <summary>Đưa một tác vụ gửi webhook vào hàng đợi.</summary>
    Task<bool> PublishWebhookAsync(WebhookPayload payload, CancellationToken ct = default);
    /// <summary>Đưa một tác vụ nhập dữ liệu vào hàng đợi.</summary>
    Task<bool> PublishImportAsync(ImportPayload payload, CancellationToken ct = default);
    /// <summary>Đưa một tin nhắn Slack vào hàng đợi.</summary>
    Task<bool> PublishSlackPostAsync(SlackPostPayload payload, CancellationToken ct = default);
}
