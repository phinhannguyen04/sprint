using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Persistence contract implemented by <c>DirectMessageStore</c> in Devlane.Infrastructure.</summary>
public interface IDirectMessageStore
{
    /// <summary>Thêm một tin nhắn mới.</summary>
    Task CreateAsync(DirectMessage m, CancellationToken ct);

    /// <summary>Liệt kê tin nhắn giữa hai người, có thể chỉ lấy sau một thời điểm.</summary>
    Task<List<DirectMessage>> ListBetweenAsync(Guid ws, Guid a, Guid b, DateTime? after, int limit, CancellationToken ct);

    /// <summary>Đánh dấu đã đọc các tin nhắn từ người đối diện.</summary>
    Task MarkThreadReadAsync(Guid ws, Guid me, Guid peer, CancellationToken ct);

    /// <summary>Đếm tin nhắn chưa đọc của người dùng trong workspace.</summary>
    Task<long> CountUnreadAsync(Guid ws, Guid me, CancellationToken ct);

    /// <summary>Lấy tin nhắn mới nhất của từng cuộc trò chuyện.</summary>
    Task<List<ConversationSummary>> ListConversationsAsync(Guid ws, Guid me, CancellationToken ct);
}
