using Devlane.Domain.Workspaces;

namespace Devlane.Application.Workspaces;

/// <summary>Persistence contract implemented by <c>WorkspaceStore</c> in Devlane.Infrastructure.</summary>
public interface IWorkspaceStore
{
    /// <summary>Lấy workspace theo slug.</summary>
    Task<Workspace?> GetBySlugAsync(string slug, CancellationToken ct = default);

    /// <summary>Liệt kê workspace mà người dùng là thành viên.</summary>
    Task<IReadOnlyList<Workspace>> ListByMemberAsync(Guid memberId, CancellationToken ct = default);

    /// <summary>Kiểm tra slug đã được sử dụng hay chưa.</summary>
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct = default);

    /// <summary>Creates the workspace and its owner membership atomically (Go did two best-effort inserts).</summary>
    Task CreateWithOwnerAsync(Workspace w, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của workspace.</summary>
    Task UpdateAsync(Workspace w, CancellationToken ct = default);

    /// <summary>Xoá mềm một workspace.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lấy vai trò của người dùng trong workspace, null nếu không phải thành viên.</summary>
    Task<short?> GetMemberRoleAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    /// <summary>Liệt kê thành viên của workspace kèm thông tin người dùng.</summary>
    Task<IReadOnlyList<WorkspaceMember>> ListMembersAsync(Guid workspaceId, CancellationToken ct = default);

    /// <summary>Lấy slug của workspace theo id.</summary>
    Task<string?> GetSlugByIdAsync(Guid workspaceId, CancellationToken ct = default);
}
