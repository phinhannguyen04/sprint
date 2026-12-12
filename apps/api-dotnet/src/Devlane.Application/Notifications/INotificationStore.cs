using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Persistence contract implemented by <c>NotificationStore</c> in Devlane.Infrastructure.</summary>
public interface INotificationStore
{
    Task CreateManyAsync(IEnumerable<Notification> list, CancellationToken ct);

    Task<IReadOnlyList<Notification>> ListByReceiverAsync(Guid receiverId, Guid? workspaceId, NotifListOpts o, CancellationToken ct);

    Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct);

    Task MarkReadAsync(Guid id, Guid recv, CancellationToken ct);

    Task MarkUnreadAsync(Guid id, Guid recv, CancellationToken ct);

    Task SnoozeAsync(Guid id, Guid recv, DateTime until, CancellationToken ct);

    Task UnsnoozeAsync(Guid id, Guid recv, CancellationToken ct);

    Task ArchiveAsync(Guid id, Guid recv, CancellationToken ct);

    Task UnarchiveAsync(Guid id, Guid recv, CancellationToken ct);

    Task MarkAllReadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct);

    Task<(long Total, long Mentions)> CountUnreadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct);

    Task DeleteByEntityAsync(Guid entityId, CancellationToken ct);
}
