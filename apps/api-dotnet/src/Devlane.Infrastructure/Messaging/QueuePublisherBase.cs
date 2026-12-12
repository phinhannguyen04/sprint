using Devlane.Application.Messaging;

namespace Devlane.Infrastructure.Messaging;

public abstract class QueuePublisherBase : IQueuePublisher
{
    public abstract bool Enabled { get; }
    /// <inheritdoc />
    public abstract Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default);
    /// <inheritdoc />
    public Task<bool> PublishSendEmailAsync(SendEmailPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Emails, new { type = Queues.TaskSendEmail, payload = p }, ct);
    /// <inheritdoc />
    public Task<bool> PublishWebhookAsync(WebhookPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Webhooks, new { type = Queues.TaskWebhookDeliver, payload = p }, ct);
    /// <inheritdoc />
    public Task<bool> PublishImportAsync(ImportPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Imports, new { type = Queues.TaskImportRun, payload = p }, ct);
    /// <inheritdoc />
    public Task<bool> PublishSlackPostAsync(SlackPostPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Slack, new { type = Queues.TaskSlackPost, payload = p }, ct);
}
