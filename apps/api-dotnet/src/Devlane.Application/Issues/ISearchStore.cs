namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>SearchStore</c> in Devlane.Infrastructure.</summary>
public interface ISearchStore
{
    /// <summary>Tìm kiếm issue, epic, cycle, module và các đối tượng khác trong workspace theo từ khoá.</summary>
    Task<SearchResults> SearchAsync(Guid workspaceId, string query, Guid? projectId, int limit, Guid userId, bool seeAll, CancellationToken ct = default);
}
