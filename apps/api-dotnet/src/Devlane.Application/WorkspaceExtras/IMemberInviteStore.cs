using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Persistence contract implemented by <c>MemberInviteStore</c> in Devlane.Infrastructure.</summary>
public interface IMemberInviteStore
{
    /// <summary>Lấy workspace theo id.</summary>
    Task<Workspace?> GetWorkspaceByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Lấy thành viên workspace theo id bản ghi.</summary>
    Task<MemberRow?> GetMemberByPkAsync(Guid id, CancellationToken ct);

    /// <summary>Đổi vai trò của thành viên workspace.</summary>
    Task<DateTime> UpdateMemberRoleAsync(Guid id, short role, CancellationToken ct);

    /// <summary>Xoá mềm một thành viên workspace.</summary>
    Task SoftDeleteMemberAsync(Guid workspaceId, Guid memberId, CancellationToken ct);

    /// <summary>Thêm lời mời vào workspace.</summary>
    Task CreateInviteAsync(WorkspaceInvite inv, CancellationToken ct);

    /// <summary>Lấy lời mời theo id.</summary>
    Task<WorkspaceInvite?> GetInviteByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Lấy lời mời chưa được chấp nhận theo token.</summary>
    Task<WorkspaceInvite?> GetInviteByTokenAsync(string token, CancellationToken ct);

    /// <summary>Liệt kê lời mời của workspace.</summary>
    Task<IReadOnlyList<WorkspaceInvite>> ListInvitesAsync(Guid workspaceId, CancellationToken ct);

    /// <summary>Liệt kê lời mời đang chờ của một email.</summary>
    Task<IReadOnlyList<WorkspaceInvite>> ListPendingByEmailAsync(string email, CancellationToken ct);

    /// <summary>Xoá mềm một lời mời.</summary>
    Task SoftDeleteInviteAsync(Guid id, CancellationToken ct);

    /// <summary>Marks the invite accepted and adds/revives the membership atomically (Go: upsertWorkspaceMember).</summary>
    Task AcceptAsync(WorkspaceInvite inv, Guid workspaceId, Guid userId, CancellationToken ct);
}
