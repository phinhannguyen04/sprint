using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Persistence contract implemented by <c>DirectMessageStore</c> in Devlane.Infrastructure.</summary>
public interface IDirectMessageStore
{
    Task CreateAsync(DirectMessage m, CancellationToken ct);

    Task<List<DirectMessage>> ListBetweenAsync(Guid ws, Guid a, Guid b, DateTime? after, int limit, CancellationToken ct);

    Task MarkThreadReadAsync(Guid ws, Guid me, Guid peer, CancellationToken ct);

    Task<long> CountUnreadAsync(Guid ws, Guid me, CancellationToken ct);

    Task<List<ConversationSummary>> ListConversationsAsync(Guid ws, Guid me, CancellationToken ct);
}
