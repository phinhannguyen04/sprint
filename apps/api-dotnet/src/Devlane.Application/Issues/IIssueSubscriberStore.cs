namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>IssueSubscriberStore</c> in Devlane.Infrastructure.</summary>
public interface IIssueSubscriberStore
{
    /// <summary>Idempotent: re-subscribing is a no-op.</summary>
    Task SubscribeAsync(Guid issueId, Guid subscriberId, Guid projectId, Guid workspaceId, CancellationToken ct = default);

    Task UnsubscribeAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default);

    Task<List<Guid>> ListByIssueAsync(Guid issueId, CancellationToken ct = default);

    Task<bool> IsSubscribedAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default);
}
