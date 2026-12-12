using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>CommentStore</c> in Devlane.Infrastructure.</summary>
public interface ICommentStore
{
    /// <summary>Thêm một bình luận mới.</summary>
    Task CreateAsync(IssueComment cm, CancellationToken ct = default);

    /// <summary>Lấy bình luận theo id.</summary>
    Task<IssueComment?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê bình luận của issue theo thời gian tạo.</summary>
    Task<List<IssueComment>> ListByIssueAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Liệt kê các bình luận gần nhất do một người dùng tạo.</summary>
    Task<List<IssueComment>> ListByCreatedByAsync(Guid userId, int limit, CancellationToken ct = default);

    /// <summary>Lưu nội dung và phạm vi hiển thị của bình luận.</summary>
    Task UpdateAsync(IssueComment cm, CancellationToken ct = default);

    /// <summary>Xoá mềm một bình luận.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);
}
