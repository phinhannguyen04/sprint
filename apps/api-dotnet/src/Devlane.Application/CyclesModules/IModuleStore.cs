using Devlane.Domain.CyclesModules;

namespace Devlane.Application.CyclesModules;

/// <summary>Persistence contract implemented by <c>ModuleStore</c> in Devlane.Infrastructure.</summary>
public interface IModuleStore
{
    /// <summary>Thêm module mới cùng danh sách thành viên trong một transaction.</summary>
    Task CreateAsync(Module m, IReadOnlyList<Guid> memberIds, Guid actor, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của module và thay danh sách thành viên nếu được gửi.</summary>
    Task UpdateAsync(Module m, IReadOnlyList<Guid>? memberIds, Guid actor, CancellationToken ct = default);

    /// <summary>Lấy module theo id, bỏ qua bản ghi đã xoá.</summary>
    Task<Module?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê module của project theo thứ tự sắp xếp.</summary>
    Task<IReadOnlyList<Module>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Xoá mềm một module.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Gán issue vào module.</summary>
    Task AddModuleIssueAsync(Guid moduleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default);

    /// <summary>Gỡ issue khỏi module.</summary>
    Task RemoveModuleIssueAsync(Guid moduleId, Guid issueId, CancellationToken ct = default);

    /// <summary>Liệt kê id các issue thuộc module.</summary>
    Task<List<Guid>> ListModuleIssueIdsAsync(Guid moduleId, CancellationToken ct = default);

    /// <summary>Đếm số issue của từng module trong project.</summary>
    Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Đếm số issue của một module.</summary>
    Task<int> CountAsync(Guid moduleId, CancellationToken ct = default);

    /// <summary>Liệt kê id thành viên của module.</summary>
    Task<List<Guid>> ListMemberIdsAsync(Guid moduleId, CancellationToken ct = default);

    /// <summary>Lấy id thành viên của mọi module trong project, nhóm theo module.</summary>
    Task<Dictionary<Guid, List<Guid>>> MemberIdsByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Đếm issue theo nhóm trạng thái cho mọi module của project.</summary>
    Task<Dictionary<Guid, Dictionary<string, int>>> DistributionByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Liệt kê các liên kết của module, mới nhất trước.</summary>
    Task<IReadOnlyList<ModuleLink>> ListLinksAsync(Guid moduleId, CancellationToken ct = default);

    /// <summary>Thêm một liên kết vào module.</summary>
    Task CreateLinkAsync(ModuleLink l, CancellationToken ct = default);

    /// <summary>Lấy liên kết của module theo id.</summary>
    Task<ModuleLink?> GetLinkAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lưu thay đổi tiêu đề và URL của liên kết.</summary>
    Task UpdateLinkAsync(ModuleLink l, CancellationToken ct = default);

    /// <summary>Xoá một liên kết của module.</summary>
    Task DeleteLinkAsync(Guid id, CancellationToken ct = default);
}
