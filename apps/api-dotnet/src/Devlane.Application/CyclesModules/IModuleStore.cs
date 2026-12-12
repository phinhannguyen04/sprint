using Devlane.Domain.CyclesModules;

namespace Devlane.Application.CyclesModules;

/// <summary>Persistence contract implemented by <c>ModuleStore</c> in Devlane.Infrastructure.</summary>
public interface IModuleStore
{
    Task CreateAsync(Module m, IReadOnlyList<Guid> memberIds, Guid actor, CancellationToken ct = default);

    Task UpdateAsync(Module m, IReadOnlyList<Guid>? memberIds, Guid actor, CancellationToken ct = default);

    Task<Module?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Module>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

    Task DeleteAsync(Guid id, CancellationToken ct = default);

    Task AddModuleIssueAsync(Guid moduleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default);

    Task RemoveModuleIssueAsync(Guid moduleId, Guid issueId, CancellationToken ct = default);

    Task<List<Guid>> ListModuleIssueIdsAsync(Guid moduleId, CancellationToken ct = default);

    Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default);

    Task<int> CountAsync(Guid moduleId, CancellationToken ct = default);

    Task<List<Guid>> ListMemberIdsAsync(Guid moduleId, CancellationToken ct = default);

    Task<Dictionary<Guid, List<Guid>>> MemberIdsByProjectAsync(Guid projectId, CancellationToken ct = default);

    Task<Dictionary<Guid, Dictionary<string, int>>> DistributionByProjectAsync(Guid projectId, CancellationToken ct = default);

    Task<IReadOnlyList<ModuleLink>> ListLinksAsync(Guid moduleId, CancellationToken ct = default);

    Task CreateLinkAsync(ModuleLink l, CancellationToken ct = default);

    Task<ModuleLink?> GetLinkAsync(Guid id, CancellationToken ct = default);

    Task UpdateLinkAsync(ModuleLink l, CancellationToken ct = default);

    Task DeleteLinkAsync(Guid id, CancellationToken ct = default);
}
