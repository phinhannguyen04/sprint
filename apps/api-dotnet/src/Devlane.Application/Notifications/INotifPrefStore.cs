using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Persistence contract implemented by <c>NotifPrefStore</c> in Devlane.Infrastructure.</summary>
public interface INotifPrefStore
{
    Task<NotifPref?> GetScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct);

    /// <summary>Most specific row: project, else workspace, else account. Null when nothing is stored.</summary>
    Task<NotifPref?> ResolveAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct);

    Task UpsertScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, NotifPref p, CancellationToken ct);
}
