using Devlane.Domain.Users;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Persistence contract implemented by <c>ApiTokenStore</c> in Devlane.Infrastructure.</summary>
public interface IApiTokenStore
{
    Task<string> CreateAsync(Guid userId, Guid? workspaceId, string label, string? description, DateTime? expiredAt, CancellationToken ct);

    Task<IReadOnlyList<ApiToken>> ListByUserAsync(Guid userId, CancellationToken ct);

    Task<IReadOnlyList<ApiToken>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct);

    Task<bool> DeleteAsync(Guid tokenId, Guid userId, CancellationToken ct);

    Task<bool> DeleteByWorkspaceAsync(Guid tokenId, Guid workspaceId, CancellationToken ct);

    Task<ApiToken?> GetActiveByHashAsync(string hash, CancellationToken ct);

    Task UpdateLastUsedAsync(Guid id, CancellationToken ct);
}
