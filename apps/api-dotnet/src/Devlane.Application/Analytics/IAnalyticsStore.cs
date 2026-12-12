namespace Devlane.Application.Analytics;

/// <summary>Persistence contract implemented by <c>AnalyticsStore</c> in Devlane.Infrastructure.</summary>
public interface IAnalyticsStore
{
    Task<AnalyticsResult> GetAsync(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll, CancellationToken ct);

    Task<List<ExportRow>> ExportAsync(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll, CancellationToken ct);
}
