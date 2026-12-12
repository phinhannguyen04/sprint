using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Persistence contract implemented by <c>FavoriteStore</c> in Devlane.Infrastructure.</summary>
public interface IFavoriteStore
{
    /// <summary>Liệt kê id các đối tượng được yêu thích theo loại.</summary>
    Task<IReadOnlyList<Guid>> ListEntityIdsByUserAsync(Guid userId, string entityType, Guid? workspaceId = null, CancellationToken ct = default);

    /// <summary>Liệt kê id các project được yêu thích.</summary>
    Task<IReadOnlyList<Guid>> ListProjectIdsByUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Kiểm tra đối tượng đã được yêu thích hay chưa.</summary>
    Task<bool> IsFavoritedAsync(Guid userId, string entityType, Guid entityId, CancellationToken ct = default);

    /// <summary>Liệt kê mục yêu thích của người dùng trong workspace theo thứ tự.</summary>
    Task<IReadOnlyList<UserFavorite>> ListByUserAndWorkspaceAsync(Guid userId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Lấy mục yêu thích theo id thuộc người dùng.</summary>
    Task<UserFavorite?> GetOwnedByIdAsync(Guid userId, Guid id, CancellationToken ct = default);

    /// <summary>Idempotent insert (a duplicate (user, entity_type, entity_identifier) is a no-op); returns the persisted row.</summary>
    Task<UserFavorite> AddEntityAsync(UserFavorite f, CancellationToken ct = default);

    /// <summary>Thêm project vào mục yêu thích.</summary>
    Task<UserFavorite> AddProjectAsync(Guid userId, Guid workspaceId, Guid projectId, CancellationToken ct = default);

    /// <summary>Tạo một thư mục mục yêu thích.</summary>
    Task<UserFavorite> CreateFolderAsync(UserFavorite f, CancellationToken ct = default);

    /// <summary>Gỡ một đối tượng khỏi mục yêu thích.</summary>
    Task RemoveEntityAsync(Guid userId, string entityType, Guid entityId, CancellationToken ct = default);

    /// <summary>Gỡ project khỏi mục yêu thích.</summary>
    Task RemoveProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default);

    /// <summary>Writes the given columns (name / parent_id / sort_order) for the user's favorite.</summary>
    Task UpdateOwnedAsync(Guid userId, Guid id, Dictionary<string, object?> fields, CancellationToken ct = default);

    /// <summary>Removes the favorite; when a folder, its children first move to the top level.</summary>
    Task DeleteOwnedAsync(Guid userId, Guid id, CancellationToken ct = default);
}
