using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>EstimateStore</c> in Devlane.Infrastructure.</summary>
public interface IEstimateStore
{
    Task CreateAsync(Estimate e, CancellationToken ct);

    Task<Estimate?> GetAsync(Guid id, CancellationToken ct);

    Task<List<Estimate>> ListByProjectAsync(Guid projectId, CancellationToken ct);

    Task UpdateAsync(Estimate e, CancellationToken ct);

    Task DeleteAsync(Guid id, CancellationToken ct);

    Task<List<EstimatePoint>> ListPointsAsync(Guid estimateId, CancellationToken ct);

    Task ReplacePointsAsync(Estimate e, IEnumerable<EstimatePointInput> points, Guid userId, CancellationToken ct);

    Task ClearLastUsedExceptAsync(Guid projectId, Guid keepId, CancellationToken ct);
}
