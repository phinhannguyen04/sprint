using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Persistence contract implemented by <c>StateStore</c> in Devlane.Infrastructure.</summary>
public interface IStateStore
{
    /// <summary>Thêm một trạng thái mới.</summary>
    Task CreateAsync(ProjectState s, CancellationToken ct = default);

    /// <summary>Inserts a default state, reviving a soft-deleted row with the same (name, project_id) so the UNIQUE constraint doesn't block reseeding.</summary>
    Task RestoreOrCreateByNameAndProjectAsync(ProjectState s, CancellationToken ct = default);

    /// <summary>Lấy trạng thái theo id.</summary>
    Task<ProjectState?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê trạng thái của project theo thứ tự.</summary>
    Task<IReadOnlyList<ProjectState>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>The project's default state (lowest sequence if several), or null.</summary>
    Task<ProjectState?> GetDefaultByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Writes only the given columns (name/color/group/sequence/default).</summary>
    Task UpdateFieldsAsync(Guid stateId, Dictionary<string, object?> fields, CancellationToken ct = default);

    /// <summary>Cập nhật thứ tự của nhiều trạng thái trong một transaction.</summary>
    Task ReorderSequencesAsync(Guid projectId, IReadOnlyList<StateSequence> items, CancellationToken ct = default);

    /// <summary>Makes stateId the project's only default state.</summary>
    Task SetDefaultAsync(Guid projectId, Guid stateId, CancellationToken ct = default);

    /// <summary>Xoá mềm một trạng thái.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);
}
