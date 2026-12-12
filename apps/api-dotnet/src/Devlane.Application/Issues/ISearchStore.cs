namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>SearchStore</c> in Devlane.Infrastructure.</summary>
public interface ISearchStore
{
    Task<SearchResults> SearchAsync(Guid workspaceId, string query, Guid? projectId, int limit, Guid userId, bool seeAll, CancellationToken ct = default);
}
