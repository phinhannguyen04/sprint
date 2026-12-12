namespace Devlane.Application.Webhooks;

/// <summary>Other features call this when an entity changes (Go WebhookService.Dispatch). Best effort: never throws.</summary>
public interface IWebhookPublisher
{
    /// <param name="eventName">project | issue | module | cycle | issue_comment (anything else is ignored).</param>
    Task DispatchAsync(Guid workspaceId, string eventName, Dictionary<string, object?> payload, CancellationToken ct = default);
}
