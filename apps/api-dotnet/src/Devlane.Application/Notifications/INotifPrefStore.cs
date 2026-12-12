using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Persistence contract implemented by <c>NotifPrefStore</c> in Devlane.Infrastructure.</summary>
public interface INotifPrefStore
{
    /// <summary>Lấy tuỳ chọn thông báo theo phạm vi workspace hoặc project.</summary>
    Task<NotifPref?> GetScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct);

    /// <summary>Most specific row: project, else workspace, else account. Null when nothing is stored.</summary>
    Task<NotifPref?> ResolveAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct);

    /// <summary>Tạo hoặc cập nhật tuỳ chọn thông báo theo phạm vi.</summary>
    Task UpsertScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, NotifPref p, CancellationToken ct);
}
