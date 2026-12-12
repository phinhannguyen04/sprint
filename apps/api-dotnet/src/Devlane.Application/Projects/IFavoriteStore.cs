using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Persistence contract implemented by <c>FavoriteStore</c> in Devlane.Infrastructure.</summary>
public interface IFavoriteStore
{
    Task<IReadOnlyList<Guid>> ListEntityIdsByUserAsync(Guid userId, string entityType, Guid? workspaceId = null, CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListProjectIdsByUserAsync(Guid userId, CancellationToken ct = default);

    Task<bool> IsFavoritedAsync(Guid userId, string entityType, Guid entityId, CancellationToken ct = default);

    Task<IReadOnlyList<UserFavorite>> ListByUserAndWorkspaceAsync(Guid userId, Guid workspaceId, CancellationToken ct = default);

    Task<UserFavorite?> GetOwnedByIdAsync(Guid userId, Guid id, CancellationToken ct = default);

    /// <summary>Idempotent insert (a duplicate (user, entity_type, entity_identifier) is a no-op); returns the persisted row.</summary>
    Task<UserFavorite> AddEntityAsync(UserFavorite f, CancellationToken ct = default);

    Task<UserFavorite> AddProjectAsync(Guid userId, Guid workspaceId, Guid projectId, CancellationToken ct = default);

    Task<UserFavorite> CreateFolderAsync(UserFavorite f, CancellationToken ct = default);

    Task RemoveEntityAsync(Guid userId, string entityType, Guid entityId, CancellationToken ct = default);

    Task RemoveProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default);

    /// <summary>Writes the given columns (name / parent_id / sort_order) for the user's favorite.</summary>
    Task UpdateOwnedAsync(Guid userId, Guid id, Dictionary<string, object?> fields, CancellationToken ct = default);

    /// <summary>Removes the favorite; when a folder, its children first move to the top level.</summary>
    Task DeleteOwnedAsync(Guid userId, Guid id, CancellationToken ct = default);
}
