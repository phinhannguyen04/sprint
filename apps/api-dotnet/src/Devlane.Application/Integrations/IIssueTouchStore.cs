namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>IssueTouchStore</c> in Devlane.Infrastructure.</summary>
public interface IIssueTouchStore
{
    /// <summary>Kiểm tra issue có thuộc project hay không.</summary>
    Task<bool> ExistsInProjectAsync(Guid issueId, Guid projectId, CancellationToken ct);

    /// <summary>Lấy id issue và workspace theo project và số thứ tự.</summary>
    Task<IssueHandle?> GetByProjectAndSequenceAsync(Guid projectId, int sequence, CancellationToken ct);

    /// <summary>Thêm bình luận dạng HTML vào issue.</summary>
    Task CreateCommentAsync(IssueHandle issue, string html, CancellationToken ct);

    /// <summary>Đổi trạng thái của issue.</summary>
    Task SetStateAsync(Guid issueId, Guid stateId, CancellationToken ct);
}
