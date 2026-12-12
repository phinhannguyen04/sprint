using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Persistence contract implemented by <c>MemberInviteStore</c> in Devlane.Infrastructure.</summary>
public interface IMemberInviteStore
{
    Task<Workspace?> GetWorkspaceByIdAsync(Guid id, CancellationToken ct);

    Task<MemberRow?> GetMemberByPkAsync(Guid id, CancellationToken ct);

    Task<DateTime> UpdateMemberRoleAsync(Guid id, short role, CancellationToken ct);

    Task SoftDeleteMemberAsync(Guid workspaceId, Guid memberId, CancellationToken ct);

    Task CreateInviteAsync(WorkspaceInvite inv, CancellationToken ct);

    Task<WorkspaceInvite?> GetInviteByIdAsync(Guid id, CancellationToken ct);

    Task<WorkspaceInvite?> GetInviteByTokenAsync(string token, CancellationToken ct);

    Task<IReadOnlyList<WorkspaceInvite>> ListInvitesAsync(Guid workspaceId, CancellationToken ct);

    Task<IReadOnlyList<WorkspaceInvite>> ListPendingByEmailAsync(string email, CancellationToken ct);

    Task SoftDeleteInviteAsync(Guid id, CancellationToken ct);

    /// <summary>Marks the invite accepted and adds/revives the membership atomically (Go: upsertWorkspaceMember).</summary>
    Task AcceptAsync(WorkspaceInvite inv, Guid workspaceId, Guid userId, CancellationToken ct);
}
