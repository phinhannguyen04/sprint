using Devlane.Application.Webhooks;
using Devlane.Domain.Webhooks;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Persistence contract implemented by <c>WebhookStore</c> in Devlane.Infrastructure.</summary>
public interface IWebhookStore
{
    /// <summary>Thêm một webhook.</summary>
    Task CreateAsync(Webhook w, CancellationToken ct);

    /// <summary>Liệt kê webhook của workspace.</summary>
    Task<IReadOnlyList<Webhook>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct);

    /// <summary>Lấy webhook theo id trong workspace.</summary>
    Task<Webhook?> GetByIdAsync(Guid workspaceId, Guid id, CancellationToken ct);

    /// <summary>Lưu thay đổi của webhook.</summary>
    Task UpdateAsync(Webhook w, CancellationToken ct);

    /// <summary>Xoá mềm một webhook.</summary>
    Task DeleteAsync(Guid workspaceId, Guid id, CancellationToken ct);

    /// <summary>Liệt kê nhật ký gửi của webhook.</summary>
    Task<IReadOnlyList<WebhookLog>> ListLogsAsync(Guid webhookId, int limit, CancellationToken ct);

    /// <summary><paramref name="eventName"/> is used as a column name, so only the known event columns are accepted.</summary>
    Task<IReadOnlyList<WebhookTarget>> ListActiveForEventAsync(Guid workspaceId, string eventName, CancellationToken ct);
}
