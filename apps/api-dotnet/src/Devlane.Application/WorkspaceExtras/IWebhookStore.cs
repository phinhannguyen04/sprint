using Devlane.Application.Webhooks;
using Devlane.Domain.Webhooks;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Persistence contract implemented by <c>WebhookStore</c> in Devlane.Infrastructure.</summary>
public interface IWebhookStore
{
    Task CreateAsync(Webhook w, CancellationToken ct);

    Task<IReadOnlyList<Webhook>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct);

    Task<Webhook?> GetByIdAsync(Guid workspaceId, Guid id, CancellationToken ct);

    Task UpdateAsync(Webhook w, CancellationToken ct);

    Task DeleteAsync(Guid workspaceId, Guid id, CancellationToken ct);

    Task<IReadOnlyList<WebhookLog>> ListLogsAsync(Guid webhookId, int limit, CancellationToken ct);

    /// <summary><paramref name="eventName"/> is used as a column name, so only the known event columns are accepted.</summary>
    Task<IReadOnlyList<WebhookTarget>> ListActiveForEventAsync(Guid workspaceId, string eventName, CancellationToken ct);
}
