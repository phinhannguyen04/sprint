using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Persistence contract implemented by <c>LabelStore</c> in Devlane.Infrastructure.</summary>
public interface ILabelStore
{
    Task CreateAsync(ProjectLabel l, CancellationToken ct = default);

    Task<ProjectLabel?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectLabel>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectLabel>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default);

    Task UpdateAsync(ProjectLabel l, CancellationToken ct = default);

    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);
}
