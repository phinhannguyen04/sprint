using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Persistence contract implemented by <c>ProjectStore</c> in Devlane.Infrastructure.</summary>
public interface IProjectStore
{
    /// <summary>Lấy project theo id.</summary>
    Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lấy project theo mã định danh trong workspace.</summary>
    Task<Project?> GetByWorkspaceAndIdentifierAsync(Guid workspaceId, string identifier, CancellationToken ct = default);

    /// <summary>Kiểm tra project có thuộc workspace hay không.</summary>
    Task<bool> IsInWorkspaceAsync(Guid projectId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Liệt kê project đang hoạt động của workspace.</summary>
    Task<IReadOnlyList<Project>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default);

    /// <summary>Liệt kê project mà người dùng được thấy trong workspace.</summary>
    Task<IReadOnlyList<Project>> ListVisibleByWorkspaceAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    /// <summary>Liệt kê project đã lưu trữ của workspace.</summary>
    Task<IReadOnlyList<Project>> ListArchivedAsync(Guid workspaceId, CancellationToken ct = default);

    /// <summary>Liệt kê project đã lưu trữ mà người dùng được thấy.</summary>
    Task<IReadOnlyList<Project>> ListArchivedVisibleAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    /// <summary>Liệt kê project bật tự động lưu trữ issue.</summary>
    Task<IReadOnlyList<Project>> ListWithAutoArchiveAsync(CancellationToken ct = default);

    /// <summary>Liệt kê project bật tự động đóng issue.</summary>
    Task<IReadOnlyList<Project>> ListWithAutoCloseAsync(CancellationToken ct = default);

    /// <summary>Inserts the project and its creator's membership in one transaction.</summary>
    Task CreateWithCreatorMemberAsync(Project p, Guid creatorId, short role, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của project.</summary>
    Task UpdateAsync(Project p, CancellationToken ct = default);

    /// <summary>Xoá mềm một project.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lưu trữ hoặc bỏ lưu trữ project.</summary>
    Task SetArchivedAsync(Guid id, bool archived, CancellationToken ct = default);

    /// <summary>Liệt kê thành viên của project.</summary>
    Task<IReadOnlyList<ProjectMember>> ListMembersAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Lấy thành viên project theo id người dùng.</summary>
    Task<ProjectMember?> GetMemberAsync(Guid projectId, Guid memberId, CancellationToken ct = default);

    /// <summary>Lấy thành viên project theo id bản ghi.</summary>
    Task<ProjectMember?> GetMemberByPkAsync(Guid id, CancellationToken ct = default);

    /// <summary>Đổi vai trò của thành viên project.</summary>
    Task UpdateMemberRoleAsync(ProjectMember m, CancellationToken ct = default);

    /// <summary>Gỡ thành viên khỏi project theo id người dùng.</summary>
    Task DeleteMemberAsync(Guid projectId, Guid memberId, CancellationToken ct = default);

    /// <summary>Gỡ thành viên khỏi project theo id bản ghi.</summary>
    Task DeleteMemberByPkAsync(Guid id, CancellationToken ct = default);

    /// <summary>Marks the invite accepted and adds the user to the project in one transaction.</summary>
    Task AcceptInviteAsync(ProjectInvite inv, Project p, Guid userId, CancellationToken ct = default);

    /// <summary>Thêm một lời mời vào project.</summary>
    Task CreateInviteAsync(ProjectInvite inv, CancellationToken ct = default);

    /// <summary>Lấy lời mời theo id.</summary>
    Task<ProjectInvite?> GetInviteByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lấy lời mời chưa được chấp nhận theo token.</summary>
    Task<ProjectInvite?> GetInviteByTokenAsync(string token, CancellationToken ct = default);

    /// <summary>Liệt kê lời mời của project.</summary>
    Task<IReadOnlyList<ProjectInvite>> ListInvitesAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Liệt kê lời mời đang chờ của một email.</summary>
    Task<IReadOnlyList<ProjectInvite>> ListPendingInvitesByEmailAsync(string email, CancellationToken ct = default);

    /// <summary>Xoá mềm một lời mời.</summary>
    Task DeleteInviteAsync(Guid id, CancellationToken ct = default);
}
