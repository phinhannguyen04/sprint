using Devlane.Domain.Workspaces;

namespace Devlane.Application.Workspaces;

/// <summary>Persistence contract implemented by <c>WorkspaceStore</c> in Devlane.Infrastructure.</summary>
public interface IWorkspaceStore
{
    Task<Workspace?> GetBySlugAsync(string slug, CancellationToken ct = default);

    Task<IReadOnlyList<Workspace>> ListByMemberAsync(Guid memberId, CancellationToken ct = default);

    Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct = default);

    /// <summary>Creates the workspace and its owner membership atomically (Go did two best-effort inserts).</summary>
    Task CreateWithOwnerAsync(Workspace w, CancellationToken ct = default);

    Task UpdateAsync(Workspace w, CancellationToken ct = default);

    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);

    Task<short?> GetMemberRoleAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<WorkspaceMember>> ListMembersAsync(Guid workspaceId, CancellationToken ct = default);

    Task<string?> GetSlugByIdAsync(Guid workspaceId, CancellationToken ct = default);
}
