namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>IssueSubscriberStore</c> in Devlane.Infrastructure.</summary>
public interface IIssueSubscriberStore
{
    /// <summary>Idempotent: re-subscribing is a no-op.</summary>
    Task SubscribeAsync(Guid issueId, Guid subscriberId, Guid projectId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Huỷ theo dõi issue của một người dùng.</summary>
    Task UnsubscribeAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default);

    /// <summary>Liệt kê id những người đang theo dõi issue.</summary>
    Task<List<Guid>> ListByIssueAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Kiểm tra người dùng có đang theo dõi issue hay không.</summary>
    Task<bool> IsSubscribedAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default);
}
