using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Persistence contract implemented by <c>NotificationStore</c> in Devlane.Infrastructure.</summary>
public interface INotificationStore
{
    /// <summary>Thêm nhiều thông báo.</summary>
    Task CreateManyAsync(IEnumerable<Notification> list, CancellationToken ct);

    /// <summary>Liệt kê thông báo của người nhận theo bộ lọc.</summary>
    Task<IReadOnlyList<Notification>> ListByReceiverAsync(Guid receiverId, Guid? workspaceId, NotifListOpts o, CancellationToken ct);

    /// <summary>Lấy thông báo theo id.</summary>
    Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Đánh dấu thông báo đã đọc.</summary>
    Task MarkReadAsync(Guid id, Guid recv, CancellationToken ct);

    /// <summary>Đánh dấu thông báo chưa đọc.</summary>
    Task MarkUnreadAsync(Guid id, Guid recv, CancellationToken ct);

    /// <summary>Tạm ẩn thông báo đến một thời điểm.</summary>
    Task SnoozeAsync(Guid id, Guid recv, DateTime until, CancellationToken ct);

    /// <summary>Bỏ tạm ẩn thông báo.</summary>
    Task UnsnoozeAsync(Guid id, Guid recv, CancellationToken ct);

    /// <summary>Lưu trữ thông báo.</summary>
    Task ArchiveAsync(Guid id, Guid recv, CancellationToken ct);

    /// <summary>Bỏ lưu trữ thông báo.</summary>
    Task UnarchiveAsync(Guid id, Guid recv, CancellationToken ct);

    /// <summary>Đánh dấu đã đọc mọi thông báo đang hiển thị của người nhận.</summary>
    Task MarkAllReadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct);

    /// <summary>Đếm thông báo chưa đọc, gồm tổng số và số lượt được nhắc.</summary>
    Task<(long Total, long Mentions)> CountUnreadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct);

    /// <summary>Xoá các thông báo gắn với một đối tượng.</summary>
    Task DeleteByEntityAsync(Guid entityId, CancellationToken ct);
}
