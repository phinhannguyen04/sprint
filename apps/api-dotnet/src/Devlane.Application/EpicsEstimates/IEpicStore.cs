using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>EpicStore</c> in Devlane.Infrastructure.</summary>
public interface IEpicStore
{
    Task<IReadOnlyList<EpicIssue>> ListEpicsAsync(Guid projectId, CancellationToken ct);

    Task<IReadOnlyList<EpicIssue>> ListChildrenAsync(Guid epicId, CancellationToken ct);

    Task<EpicIssue?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Per-epic child counts by state group (epics without children are absent).</summary>
    Task<Dictionary<Guid, Dictionary<string, int>>> ProgressAsync(Guid projectId, CancellationToken ct);

    Task<bool> StateInProjectAsync(Guid stateId, Guid projectId, CancellationToken ct);

    Task<bool> LabelInProjectAsync(Guid labelId, Guid projectId, CancellationToken ct);

    Task<bool> IsWorkspaceMemberAsync(Guid workspaceId, Guid userId, CancellationToken ct);

    Task<Guid?> DefaultStateAsync(Guid projectId, CancellationToken ct);

    Task<EpicIssue> CreateAsync(EpicIssue e, CancellationToken ct);

    Task UpdateAsync(EpicIssue e, Guid userId, string? name, string? priority, string? descriptionHtml, bool descriptionSet, Guid? stateId, List<Guid>? assignees, List<Guid>? labels, CancellationToken ct);

    Task SetParentAsync(Guid issueId, Guid? parentId, Guid userId, CancellationToken ct);

    Task SoftDeleteAsync(Guid id, CancellationToken ct);

    Task SetEstimatePointAsync(Guid issueId, Guid pointId, Guid userId, CancellationToken ct);
}
