using Devlane.Domain.CyclesModules;

namespace Devlane.Application.CyclesModules;

/// <summary>Persistence contract implemented by <c>CycleStore</c> in Devlane.Infrastructure.</summary>
public interface ICycleStore
{
    Task CreateAsync(Cycle cy, CancellationToken ct = default);

    Task<Cycle?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Cycle>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

    Task UpdateAsync(Cycle cy, CancellationToken ct = default);

    Task DeleteAsync(Guid id, CancellationToken ct = default);

    Task AddCycleIssueAsync(Guid cycleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default);

    Task RemoveCycleIssueAsync(Guid cycleId, Guid issueId, CancellationToken ct = default);

    Task<List<Guid>> ListCycleIssueIdsAsync(Guid cycleId, CancellationToken ct = default);

    /// <summary>Moves every incomplete issue (backlog/unstarted/started or no state) from the source cycle to the target, atomically.</summary>
    Task<int> TransferIncompleteAsync(Guid sourceId, Cycle target, Guid userId, CancellationToken ct = default);

    Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default);

    Task<int> CountAsync(Guid cycleId, CancellationToken ct = default);

    Task<Dictionary<string, int>> StateDistributionAsync(Guid cycleId, CancellationToken ct = default);

    Task<Dictionary<Guid, Dictionary<string, int>>> DistributionByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>date -> number of issues in a "completed" state group last updated that day.</summary>
    Task<SortedDictionary<string, int>> CompletionChartAsync(Guid cycleId, CancellationToken ct = default);

    Task<Guid?> IssueProjectAsync(Guid issueId, CancellationToken ct = default);
}
