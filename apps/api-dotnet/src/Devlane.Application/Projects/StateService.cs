using Devlane.Application.Common;
using Devlane.Domain.Projects;

namespace Devlane.Application.Projects;

/// <summary>State của project.</summary>
public sealed class StateService(IStateStore ss, ProjectService projects)
{
    private static readonly HashSet<string> ValidGroups = ["backlog", "unstarted", "started", "completed", "cancelled"];

    private static readonly (string Name, string Color, double Sequence, string Group, bool IsDefault)[] Defaults =
    [
        ("Backlog", "#60646C", 15000, "backlog", true),
        ("Todo", "#60646C", 25000, "unstarted", false),
        ("In Progress", "#F59E0B", 35000, "started", false),
        ("Done", "#46A758", 45000, "completed", false),
        ("Cancelled", "#9AA4BC", 55000, "cancelled", false),
    ];

    /// <summary>Kiểm tra quyền truy cập project của người dùng.</summary>
    private Task<ProjectAccess> Access(string slug, Guid projectId, Guid userId, CancellationToken ct) =>
        projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true);

    /// <summary>Liệt kê trạng thái của project, tạo bộ mặc định nếu chưa có.</summary>
    public async Task<IReadOnlyList<ProjectState>> ListAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var list = await ss.ListByProjectAsync(projectId, ct);
        if (list.Count > 0)
        {
            return list;
        }
        await EnsureDefaultsAsync(projectId, a.Workspace.Id, ct);
        return await ss.ListByProjectAsync(projectId, ct);
    }

    /// <summary>Tạo các trạng thái mặc định cho project chưa có trạng thái.</summary>
    private async Task EnsureDefaultsAsync(Guid projectId, Guid workspaceId, CancellationToken ct)
    {
        if ((await ss.ListByProjectAsync(projectId, ct)).Count > 0)
        {
            return;
        }
        foreach (var d in Defaults)
        {
            await ss.RestoreOrCreateByNameAndProjectAsync(new ProjectState
            {
                Id = Guid.NewGuid(),
                Name = d.Name,
                Color = d.Color,
                Sequence = d.Sequence,
                Group = d.Group,
                Default = d.IsDefault,
                ProjectId = projectId,
                WorkspaceId = workspaceId,
            }, ct);
        }
    }

    /// <summary>Seeds the default workflow states for a project that has none.</summary>
    public async Task EnsureDefaultStatesAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        await EnsureDefaultsAsync(projectId, a.Workspace.Id, ct);
    }

    /// <summary>Tạo trạng thái mới trong project.</summary>
    public async Task<ProjectState> CreateAsync(string slug, Guid projectId, Guid userId, string name, string color, string group, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var st = new ProjectState
        {
            Id = Guid.NewGuid(),
            Name = name,
            Color = color == "" ? "#0d0d0d" : color,
            Group = group == "" ? "backlog" : group,
            ProjectId = projectId,
            WorkspaceId = a.Workspace.Id,
        };
        await ss.CreateAsync(st, ct);
        return st;
    }

    /// <summary>Lấy một trạng thái thuộc project; ném lỗi nếu không tìm thấy.</summary>
    public async Task<ProjectState> GetByIdAsync(string slug, Guid projectId, Guid stateId, Guid userId, CancellationToken ct)
    {
        await Access(slug, projectId, userId, ct);
        var st = await ss.GetByIdAsync(stateId, ct);
        if (st is null || st.ProjectId != projectId)
        {
            throw new ServiceException<ProjectError>(ProjectError.StateNotFound);
        }
        return st;
    }

    /// <summary>Cập nhật các trường được gửi lên của trạng thái.</summary>
    public async Task<ProjectState> UpdateAsync(string slug, Guid projectId, Guid stateId, Guid userId,
        string? name, string? color, string? group, double? sequence, bool? isDefault, CancellationToken ct)
    {
        var st = await GetByIdAsync(slug, projectId, stateId, userId, ct);
        var changed = new Dictionary<string, object?>();
        if (name is not null)
        {
            st.Name = name;
            changed["name"] = name;
        }
        if (color is not null)
        {
            st.Color = color;
            changed["color"] = color;
        }
        if (group is not null)
        {
            if (!ValidGroups.Contains(group))
            {
                throw new ServiceException<ProjectError>(ProjectError.InvalidStateGroup);
            }
            st.Group = group;
            changed["group"] = group;
        }
        if (sequence is { } seq)
        {
            st.Sequence = seq;
            changed["sequence"] = seq;
        }
        if (isDefault == false)
        {
            st.Default = false;
            changed["default"] = false;
        }
        await ss.UpdateFieldsAsync(stateId, changed, ct);
        if (isDefault == true)
        {
            await ss.SetDefaultAsync(projectId, stateId, ct);
            st.Default = true;
        }
        return st;
    }

    /// <summary>Sắp xếp lại thứ tự trạng thái.</summary>
    public async Task ReorderAsync(string slug, Guid projectId, Guid userId, IReadOnlyList<StateSequence> items, CancellationToken ct)
    {
        await Access(slug, projectId, userId, ct);
        await ss.ReorderSequencesAsync(projectId, items, ct);
    }

    /// <summary>Xoá một trạng thái.</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid stateId, Guid userId, CancellationToken ct)
    {
        await GetByIdAsync(slug, projectId, stateId, userId, ct);
        await ss.SoftDeleteAsync(stateId, ct);
    }
}
