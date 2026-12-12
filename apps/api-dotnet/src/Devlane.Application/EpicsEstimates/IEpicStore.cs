using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>EpicStore</c> in Devlane.Infrastructure.</summary>
public interface IEpicStore
{
    /// <summary>Liệt kê epic của project kèm người nhận và nhãn.</summary>
    Task<IReadOnlyList<EpicIssue>> ListEpicsAsync(Guid projectId, CancellationToken ct);

    /// <summary>Liệt kê các issue con của một epic.</summary>
    Task<IReadOnlyList<EpicIssue>> ListChildrenAsync(Guid epicId, CancellationToken ct);

    /// <summary>Lấy epic hoặc issue theo id kèm người nhận và nhãn.</summary>
    Task<EpicIssue?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Per-epic child counts by state group (epics without children are absent).</summary>
    Task<Dictionary<Guid, Dictionary<string, int>>> ProgressAsync(Guid projectId, CancellationToken ct);

    /// <summary>Kiểm tra trạng thái có thuộc project hay không.</summary>
    Task<bool> StateInProjectAsync(Guid stateId, Guid projectId, CancellationToken ct);

    /// <summary>Kiểm tra nhãn có thuộc project hay không.</summary>
    Task<bool> LabelInProjectAsync(Guid labelId, Guid projectId, CancellationToken ct);

    /// <summary>Kiểm tra người dùng có phải thành viên workspace hay không.</summary>
    Task<bool> IsWorkspaceMemberAsync(Guid workspaceId, Guid userId, CancellationToken ct);

    /// <summary>Lấy trạng thái mặc định của project.</summary>
    Task<Guid?> DefaultStateAsync(Guid projectId, CancellationToken ct);

    /// <summary>Tạo epic mới trong một transaction, khoá project để cấp số thứ tự an toàn.</summary>
    Task<EpicIssue> CreateAsync(EpicIssue e, CancellationToken ct);

    /// <summary>Cập nhật các trường được gửi lên của epic cùng người nhận và nhãn trong một transaction.</summary>
    Task UpdateAsync(EpicIssue e, Guid userId, string? name, string? priority, string? descriptionHtml, bool descriptionSet, Guid? stateId, List<Guid>? assignees, List<Guid>? labels, CancellationToken ct);

    /// <summary>Đặt hoặc bỏ issue cha của một issue.</summary>
    Task SetParentAsync(Guid issueId, Guid? parentId, Guid userId, CancellationToken ct);

    /// <summary>Xoá mềm một issue.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct);

    /// <summary>Gán điểm ước lượng cho issue.</summary>
    Task SetEstimatePointAsync(Guid issueId, Guid pointId, Guid userId, CancellationToken ct);
}
