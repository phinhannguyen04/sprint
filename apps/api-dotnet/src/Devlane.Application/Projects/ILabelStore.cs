using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Persistence contract implemented by <c>LabelStore</c> in Devlane.Infrastructure.</summary>
public interface ILabelStore
{
    /// <summary>Thêm một nhãn mới.</summary>
    Task CreateAsync(ProjectLabel l, CancellationToken ct = default);

    /// <summary>Lấy nhãn theo id.</summary>
    Task<ProjectLabel?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê nhãn của project.</summary>
    Task<IReadOnlyList<ProjectLabel>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Liệt kê nhãn cấp workspace.</summary>
    Task<IReadOnlyList<ProjectLabel>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của nhãn.</summary>
    Task UpdateAsync(ProjectLabel l, CancellationToken ct = default);

    /// <summary>Xoá mềm một nhãn.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);
}
