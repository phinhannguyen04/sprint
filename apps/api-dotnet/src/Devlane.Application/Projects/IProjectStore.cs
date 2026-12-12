using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Persistence contract implemented by <c>ProjectStore</c> in Devlane.Infrastructure.</summary>
public interface IProjectStore
{
    Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<Project?> GetByWorkspaceAndIdentifierAsync(Guid workspaceId, string identifier, CancellationToken ct = default);

    Task<bool> IsInWorkspaceAsync(Guid projectId, Guid workspaceId, CancellationToken ct = default);

    Task<IReadOnlyList<Project>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default);

    Task<IReadOnlyList<Project>> ListVisibleByWorkspaceAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<Project>> ListArchivedAsync(Guid workspaceId, CancellationToken ct = default);

    Task<IReadOnlyList<Project>> ListArchivedVisibleAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<Project>> ListWithAutoArchiveAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Project>> ListWithAutoCloseAsync(CancellationToken ct = default);

    /// <summary>Inserts the project and its creator's membership in one transaction.</summary>
    Task CreateWithCreatorMemberAsync(Project p, Guid creatorId, short role, CancellationToken ct = default);

    Task UpdateAsync(Project p, CancellationToken ct = default);

    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);

    Task SetArchivedAsync(Guid id, bool archived, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectMember>> ListMembersAsync(Guid projectId, CancellationToken ct = default);

    Task<ProjectMember?> GetMemberAsync(Guid projectId, Guid memberId, CancellationToken ct = default);

    Task<ProjectMember?> GetMemberByPkAsync(Guid id, CancellationToken ct = default);

    Task UpdateMemberRoleAsync(ProjectMember m, CancellationToken ct = default);

    Task DeleteMemberAsync(Guid projectId, Guid memberId, CancellationToken ct = default);

    Task DeleteMemberByPkAsync(Guid id, CancellationToken ct = default);

    /// <summary>Marks the invite accepted and adds the user to the project in one transaction.</summary>
    Task AcceptInviteAsync(ProjectInvite inv, Project p, Guid userId, CancellationToken ct = default);

    Task CreateInviteAsync(ProjectInvite inv, CancellationToken ct = default);

    Task<ProjectInvite?> GetInviteByIdAsync(Guid id, CancellationToken ct = default);

    Task<ProjectInvite?> GetInviteByTokenAsync(string token, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectInvite>> ListInvitesAsync(Guid projectId, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectInvite>> ListPendingInvitesByEmailAsync(string email, CancellationToken ct = default);

    Task DeleteInviteAsync(Guid id, CancellationToken ct = default);
}
