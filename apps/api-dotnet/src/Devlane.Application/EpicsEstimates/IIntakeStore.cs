using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>IntakeStore</c> in Devlane.Infrastructure.</summary>
public interface IIntakeStore
{
    Task<Guid> GetOrCreateDefaultAsync(Guid projectId, Guid workspaceId, Guid userId, CancellationToken ct);

    Task BackfillDraftIssuesAsync(Guid intakeId, Guid projectId, Guid workspaceId, CancellationToken ct);

    Task WakeSnoozedAsync(Guid projectId, CancellationToken ct);

    Task<List<IntakeRow>> ListAsync(Guid projectId, int[]? statuses, CancellationToken ct);

    Task<IntakeRow?> GetAsync(Guid id, CancellationToken ct);

    Task<long> CountPendingAsync(Guid projectId, CancellationToken ct);

    /// <summary>Atomically clears the work item's draft flag and marks the intake item accepted. Returns false if either row vanished.</summary>
    Task<bool> AcceptAsync(Guid itemId, Guid issueId, Guid userId, CancellationToken ct);

    Task SetStatusAsync(Guid id, int status, DateTime? snoozedTill, Guid? duplicateTo, Guid userId, CancellationToken ct);

    Task<Dictionary<Guid, IntakeIssueSummary>> IssueSummariesAsync(IEnumerable<Guid> ids, CancellationToken ct);

    Task<bool> IssueInProjectAsync(Guid issueId, Guid projectId, CancellationToken ct);
}
