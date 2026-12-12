using System.Text.Json;
using Devlane.Application.Messaging;
using Devlane.Application.Webhooks;

namespace Devlane.Infrastructure.Messaging;

public sealed class WebhookQueueHandler(IWebhookDispatcher dispatcher) : IQueueHandler
{
    public string Queue => Queues.Webhooks;
    /// <inheritdoc />
    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskWebhookDeliver)
        {
            return;
        }
        var p = doc.RootElement.GetProperty("payload").Deserialize<WebhookPayload>()!;
        await dispatcher.DeliverAsync(p, ct);
    }
}
