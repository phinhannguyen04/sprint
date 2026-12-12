using Devlane.Application.Common;
using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>Nhãn của project.</summary>
public sealed class LabelService(ILabelStore ls, ProjectService projects)
{
    /// <summary>Kiểm tra quyền truy cập project của người dùng.</summary>
    private Task<ProjectAccess> Access(string slug, Guid projectId, Guid userId, CancellationToken ct) =>
        projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true);

    /// <summary>Liệt kê nhãn của project.</summary>
    public async Task<IReadOnlyList<ProjectLabel>> ListByProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await Access(slug, projectId, userId, ct);
        return await ls.ListByProjectAsync(projectId, ct);
    }

    /// <summary>Tạo nhãn mới trong project.</summary>
    public async Task<ProjectLabel> CreateAsync(string slug, Guid projectId, Guid userId, string name, string color, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var l = new ProjectLabel { Id = Guid.NewGuid(), Name = name, Color = color, ProjectId = projectId, WorkspaceId = a.Workspace.Id };
        await ls.CreateAsync(l, ct);
        return l;
    }

    /// <summary>Lấy một nhãn thuộc workspace hoặc project; ném lỗi nếu không tìm thấy.</summary>
    public async Task<ProjectLabel> GetByIdAsync(string slug, Guid projectId, Guid labelId, Guid userId, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var l = await ls.GetByIdAsync(labelId, ct);
        // Workspace match protects workspace-level labels (ProjectId == null) as well.
        if (l is null || l.WorkspaceId != a.Workspace.Id || (l.ProjectId is { } pid && pid != projectId))
        {
            throw new ServiceException<ProjectError>(ProjectError.LabelNotFound);
        }
        return l;
    }

    /// <summary>Cập nhật tên hoặc màu của nhãn.</summary>
    public async Task<ProjectLabel> UpdateAsync(string slug, Guid projectId, Guid labelId, Guid userId, string? name, string? color, CancellationToken ct)
    {
        var l = await GetByIdAsync(slug, projectId, labelId, userId, ct);
        if (name is not null)
        {
            l.Name = name;
        }
        if (color is not null)
        {
            l.Color = color;
        }
        await ls.UpdateAsync(l, ct);
        return l;
    }

    /// <summary>Xoá một nhãn.</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid labelId, Guid userId, CancellationToken ct)
    {
        await GetByIdAsync(slug, projectId, labelId, userId, ct);
        await ls.SoftDeleteAsync(labelId, ct);
    }
}
