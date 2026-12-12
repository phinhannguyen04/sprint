using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>CommentReactionStore</c> in Devlane.Infrastructure.</summary>
public interface ICommentReactionStore
{
    /// <summary>Liệt kê cảm xúc của một bình luận.</summary>
    Task<List<Reaction>> ListByCommentAsync(Guid commentId, CancellationToken ct = default);

    /// <summary>Thêm cảm xúc vào bình luận, bỏ qua nếu đã có.</summary>
    Task<bool> AddAsync(Reaction r, CancellationToken ct = default);

    /// <summary>Gỡ một cảm xúc của người dùng.</summary>
    Task RemoveAsync(Guid commentId, Guid actorId, string reaction, CancellationToken ct = default);
}
