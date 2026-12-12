namespace Devlane.Application.Messaging;

/// <summary>Publishes tasks to RabbitMQ. When the broker is down this is <see cref="NullQueuePublisher"/> (Enabled=false, publishes are dropped and return false).</summary>
public interface IQueuePublisher
{
    bool Enabled { get; }
    Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default);
    Task<bool> PublishSendEmailAsync(SendEmailPayload payload, CancellationToken ct = default);
    Task<bool> PublishWebhookAsync(WebhookPayload payload, CancellationToken ct = default);
    Task<bool> PublishImportAsync(ImportPayload payload, CancellationToken ct = default);
    Task<bool> PublishSlackPostAsync(SlackPostPayload payload, CancellationToken ct = default);
}
