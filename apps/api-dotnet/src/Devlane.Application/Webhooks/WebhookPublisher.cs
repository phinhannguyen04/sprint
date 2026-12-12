using Devlane.Application.Messaging;
using Devlane.Application.WorkspaceExtras;

namespace Devlane.Application.Webhooks;

public sealed class WebhookPublisher(IWebhookStore webhooks, IQueuePublisher queue, IWebhookDispatcher dispatcher, ILogger<WebhookPublisher> log) : IWebhookPublisher
{
    // Whitelist doubles as the safe column name for the dynamic filter below.
    private static readonly HashSet<string> Events = ["project", "issue", "module", "cycle", "issue_comment"];

    /// <inheritdoc />
    public async Task DispatchAsync(Guid workspaceId, string eventName, Dictionary<string, object?> payload, CancellationToken ct = default)
    {
        if (!Events.Contains(eventName))
        {
            return;
        }
        try
        {
            var hooks = await webhooks.ListActiveForEventAsync(workspaceId, eventName, ct);
            foreach (var h in hooks)
            {
                var p = new WebhookPayload
                {
                    WebhookId = h.Id,
                    WorkspaceId = workspaceId.ToString(),
                    Url = h.Url,
                    Secret = h.SecretKey,
                    Event = eventName,
                    Payload = payload,
                };
                if (queue.Enabled && await queue.PublishWebhookAsync(p, ct))
                {
                    continue;
                }
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await dispatcher.DeliverAsync(p);
                    }
                    catch (Exception e)
                    {
                        log.LogWarning("webhook direct delivery failed: {Error}", e.Message);
                    }
                });
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning("webhook dispatch failed event={Event}: {Error}", eventName, e.Message);
        }
    }
}
