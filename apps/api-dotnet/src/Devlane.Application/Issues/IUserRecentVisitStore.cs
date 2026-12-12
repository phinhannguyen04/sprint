using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>UserRecentVisitStore</c> in Devlane.Infrastructure.</summary>
public interface IUserRecentVisitStore
{
    Task<List<UserRecentVisit>> ListAsync(Guid workspaceId, Guid userId, int limit, CancellationToken ct = default);

    Task UpsertAsync(Guid workspaceId, Guid userId, string entityName, Guid? entityId, Guid? projectId, CancellationToken ct = default);

    Task<(Guid WorkspaceId, string Name)?> GetPageAsync(Guid id, CancellationToken ct);
}
