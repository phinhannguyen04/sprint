using Devlane.Application.Common;
using Devlane.Application.Realtime;
using Devlane.Application.Workspaces;
using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>
/// Đọc và cập nhật hộp thông báo; tính năng khác tạo thông báo qua <see cref="EmitAsync"/>
/// (lọc theo tuỳ chọn, đẩy sự kiện realtime "notification").
/// </summary>
public sealed class NotificationService(INotificationStore ns, INotifPrefStore prefs, WorkspaceService wss, IRealtimeHub hub)
{
    /// <summary>Lấy id workspace từ slug, null nếu slug rỗng; ném lỗi nếu không có quyền.</summary>
    private async Task<Guid?> WorkspaceIdAsync(string slug, Guid userId, CancellationToken ct)
    {
        if (slug == "")
        {
            return null;
        }
        try
        {
            return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id;
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<NotifError>(NotifError.Forbidden);
        }
    }

    /// <summary>Liệt kê thông báo của người dùng theo bộ lọc.</summary>
    public async Task<IReadOnlyList<Notification>> ListAsync(string slug, Guid userId, NotifListOpts o, CancellationToken ct) =>
        await ns.ListByReceiverAsync(userId, await WorkspaceIdAsync(slug, userId, ct), o, ct);

    /// <summary>Đếm thông báo chưa đọc của người dùng.</summary>
    public async Task<(long Total, long Mentions)> UnreadCountAsync(string slug, Guid userId, CancellationToken ct) =>
        await ns.CountUnreadAsync(userId, await WorkspaceIdAsync(slug, userId, ct), ct);

    /// <summary>Đánh dấu đã đọc tất cả thông báo.</summary>
    public async Task MarkAllReadAsync(string slug, Guid userId, CancellationToken ct) =>
        await ns.MarkAllReadAsync(userId, await WorkspaceIdAsync(slug, userId, ct), ct);

    /// <summary>Tải thông báo và kiểm tra người gọi là người nhận. Không có dòng nào thì ném exception thường (500).</summary>
    private async Task OwnedAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var n = await ns.GetByIdAsync(id, ct) ?? throw new InvalidOperationException("notification not found");
        if (n.ReceiverId != userId)
        {
            throw new ServiceException<NotifError>(NotifError.Forbidden);
        }
    }

    /// <summary>Đánh dấu một thông báo đã đọc sau khi kiểm tra quyền sở hữu.</summary>
    public async Task MarkReadAsync(Guid id, Guid u, CancellationToken ct)
    {
        await OwnedAsync(id, u, ct);
        await ns.MarkReadAsync(id, u, ct);
    }
    /// <summary>Đánh dấu một thông báo chưa đọc.</summary>
    public async Task MarkUnreadAsync(Guid id, Guid u, CancellationToken ct)
    {
        await OwnedAsync(id, u, ct);
        await ns.MarkUnreadAsync(id, u, ct);
    }
    /// <summary>Lưu trữ một thông báo.</summary>
    public async Task ArchiveAsync(Guid id, Guid u, CancellationToken ct)
    {
        await OwnedAsync(id, u, ct);
        await ns.ArchiveAsync(id, u, ct);
    }
    /// <summary>Bỏ lưu trữ một thông báo.</summary>
    public async Task UnarchiveAsync(Guid id, Guid u, CancellationToken ct)
    {
        await OwnedAsync(id, u, ct);
        await ns.UnarchiveAsync(id, u, ct);
    }
    /// <summary>Bỏ tạm ẩn một thông báo.</summary>
    public async Task UnsnoozeAsync(Guid id, Guid u, CancellationToken ct)
    {
        await OwnedAsync(id, u, ct);
        await ns.UnsnoozeAsync(id, u, ct);
    }

    /// <summary>Tạm ẩn thông báo đến một thời điểm trong tương lai.</summary>
    public async Task SnoozeAsync(Guid id, Guid u, DateTime until, CancellationToken ct)
    {
        if (until <= DateTime.UtcNow)
        {
            throw new ServiceException<NotifError>(NotifError.InvalidSnooze);
        }
        await OwnedAsync(id, u, ct);
        await ns.SnoozeAsync(id, u, until, ct);
    }

    /// <summary>
    /// For other features: inserts one notification per receiver whose preference (resolved project -> workspace -> account) allows
    /// <paramref name="template"/>.Sender on the in-app channel, then pushes a realtime event. Never throws on the actor's own row
    /// (actor is excluded).
    /// </summary>
    public async Task EmitAsync(IEnumerable<Guid> receivers, Notification template, CancellationToken ct = default)
    {
        var rows = new List<Notification>();
        foreach (var r in receivers.Distinct().Where(r => r != Guid.Empty && r != template.TriggeredById))
        {
            var pref = await prefs.ResolveAsync(r, template.WorkspaceId, template.ProjectId, ct) ?? new NotifPref();
            if (!pref.Allows(template.Sender ?? "", false))
            {
                continue;
            }
            rows.Add(new Notification
            {
                Id = Guid.NewGuid(),
                Title = template.Title,
                Message = template.Message,
                Sender = template.Sender,
                ReceiverId = r,
                WorkspaceId = template.WorkspaceId,
                ProjectId = template.ProjectId,
                TriggeredById = template.TriggeredById,
                EntityIdentifier = template.EntityIdentifier,
                EntityName = template.EntityName,
            });
        }
        if (rows.Count == 0)
        {
            return;
        }
        await ns.CreateManyAsync(rows, ct);
        foreach (var r in rows)
        {
            hub.Publish(r.ReceiverId, new RealtimeEvent("notification", r.WorkspaceId));
        }
    }

    /// <summary>Xoá các thông báo gắn với một đối tượng.</summary>
    public Task DeleteByEntityAsync(Guid entityId, CancellationToken ct = default) => ns.DeleteByEntityAsync(entityId, ct);
}
