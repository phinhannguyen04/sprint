using Devlane.Application.Common;
using Devlane.Application.Projects;
using Devlane.Domain.CyclesModules;

namespace Devlane.Application.CyclesModules;

public sealed class ModuleService(IModuleStore ms, ICycleStore cs, ProjectService projects)
{
    /// <summary>Ném lỗi nếu ngày đích trước ngày bắt đầu.</summary>
    private static void ValidateDates(DateTime? s, DateTime? t)
    {
        if (s is { } a && t is { } b && b < a)
        {
            throw new ServiceException<CmError>(CmError.InvalidDates);
        }
    }

    /// <summary>Kiểm tra quyền truy cập project, quy mọi lỗi quyền thành "không tìm thấy".</summary>
    private async Task<ProjectAccess> AccessAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        try
        {
            return await projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true);
        }
        catch (ServiceException<ProjectError>)
        {
            throw new ServiceException<CmError>(CmError.NotFound);
        }
    }

    /// <summary>Liệt kê module của project kèm số issue và thành viên.</summary>
    public async Task<IReadOnlyList<Module>> ListAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var list = await ms.ListByProjectAsync(projectId, ct);
        var counts = await ms.CountByProjectAsync(projectId, ct);
        var members = await ms.MemberIdsByProjectAsync(projectId, ct);
        foreach (var m in list)
        {
            m.IssueCount = counts.GetValueOrDefault(m.Id);
            m.MemberIds = members.GetValueOrDefault(m.Id) ?? [];
        }
        return list;
    }

    /// <summary>Tạo module mới trong project kèm người phụ trách và thành viên.</summary>
    public async Task<Module> CreateAsync(string slug, Guid projectId, Guid userId, string name, string? description, string? status, DateTime? start, DateTime? target,
        Guid? lead, List<Guid> memberIds, CancellationToken ct)
    {
        var a = await AccessAsync(slug, projectId, userId, ct);
        ValidateDates(start, target);
        var m = new Module
        {
            Name = name,
            Description = description,
            Status = string.IsNullOrEmpty(status) ? "backlog" : status,
            StartDate = start,
            TargetDate = target,
            ProjectId = projectId,
            WorkspaceId = a.Workspace.Id,
            LeadId = lead,
        };
        await ms.CreateAsync(m, memberIds, userId, ct);
        m.MemberIds = await ms.ListMemberIdsAsync(m.Id, ct);
        return m;
    }

    /// <summary>Lấy một module thuộc project kèm số issue và thành viên.</summary>
    public async Task<Module> GetAsync(string slug, Guid projectId, Guid moduleId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var m = await ms.GetByIdAsync(moduleId, ct);
        if (m is null || m.ProjectId != projectId)
        {
            throw new ServiceException<CmError>(CmError.NotFound);
        }
        m.IssueCount = await ms.CountAsync(m.Id, ct);
        m.MemberIds = await ms.ListMemberIdsAsync(m.Id, ct);
        return m;
    }

    /// <summary>Cập nhật các trường được gửi lên của module.</summary>
    public async Task<Module> UpdateAsync(string slug, Guid projectId, Guid moduleId, Guid userId, string? name, string? description, string? status,
        DateField start, DateField target, bool leadSet, Guid? lead, List<Guid>? memberIds, CancellationToken ct)
    {
        var m = await GetAsync(slug, projectId, moduleId, userId, ct);
        if (!string.IsNullOrEmpty(name))
        {
            m.Name = name;
        }
        if (!string.IsNullOrEmpty(description))
        {
            m.Description = description;
        }
        if (!string.IsNullOrEmpty(status))
        {
            m.Status = status;
        }
        if (start.Set)
        {
            m.StartDate = start.Value;
        }
        if (target.Set)
        {
            m.TargetDate = target.Value;
        }
        ValidateDates(m.StartDate, m.TargetDate);
        if (leadSet)
        {
            m.LeadId = lead;
        }
        await ms.UpdateAsync(m, memberIds, userId, ct);
        m.MemberIds = await ms.ListMemberIdsAsync(m.Id, ct);
        return m;
    }

    /// <summary>Xoá mềm một module của project.</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid moduleId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var m = await ms.GetByIdAsync(moduleId, ct);
        if (m is null || m.ProjectId != projectId)
        {
            throw new ServiceException<CmError>(CmError.NotFound);
        }
        await ms.DeleteAsync(moduleId, ct);
    }

    /// <summary>Lấy phân bố trạng thái của tất cả module trong project.</summary>
    public async Task<Dictionary<Guid, Dictionary<string, int>>> ProgressBulkAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var dist = await ms.DistributionByProjectAsync(projectId, ct);
        foreach (var m in dist.Values)
        {
            m["total"] = m.Values.Sum();
        }
        return dist;
    }

    /// <summary>Liệt kê id các issue trong module.</summary>
    public async Task<List<Guid>> ListIssueIdsAsync(string slug, Guid projectId, Guid moduleId, Guid userId, CancellationToken ct)
    {
        await GetAsync(slug, projectId, moduleId, userId, ct);
        return await ms.ListModuleIssueIdsAsync(moduleId, ct);
    }

    /// <summary>Thêm một issue cùng project vào module.</summary>
    public async Task AddIssueAsync(string slug, Guid projectId, Guid moduleId, Guid issueId, Guid userId, CancellationToken ct)
    {
        var m = await GetAsync(slug, projectId, moduleId, userId, ct);
        if (await cs.IssueProjectAsync(issueId, ct) != projectId)
        {
            throw new ServiceException<CmError>(CmError.IssueNotFound);
        }
        await ms.AddModuleIssueAsync(m.Id, issueId, m.ProjectId, m.WorkspaceId, userId, ct);
    }

    /// <summary>Gỡ một issue khỏi module.</summary>
    public async Task RemoveIssueAsync(string slug, Guid projectId, Guid moduleId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await GetAsync(slug, projectId, moduleId, userId, ct);
        await ms.RemoveModuleIssueAsync(moduleId, issueId, ct);
    }

    // ---- links ----
    /// <summary>Liệt kê liên kết của module sau khi kiểm tra quyền.</summary>
    public async Task<IReadOnlyList<ModuleLink>> ListLinksAsync(string slug, Guid projectId, Guid moduleId, Guid userId, CancellationToken ct)
    {
        var m = await GetAsync(slug, projectId, moduleId, userId, ct);
        return await ms.ListLinksAsync(m.Id, ct);
    }

    /// <summary>Tạo liên kết cho module; tiêu đề trống thì dùng URL.</summary>
    public async Task<ModuleLink> CreateLinkAsync(string slug, Guid projectId, Guid moduleId, Guid userId, string? title, string url, CancellationToken ct)
    {
        var m = await GetAsync(slug, projectId, moduleId, userId, ct);
        var l = new ModuleLink
        {
            Title = string.IsNullOrEmpty(title) ? url : title,
            Url = url,
            ModuleId = m.Id,
            ProjectId = m.ProjectId,
            WorkspaceId = m.WorkspaceId,
            CreatedById = userId,
            UpdatedById = userId,
        };
        await ms.CreateLinkAsync(l, ct);
        return l;
    }

    /// <summary>Lấy liên kết và bảo đảm nó thuộc đúng module.</summary>
    private async Task<ModuleLink> ResolveLinkAsync(Guid linkId, Guid moduleId, CancellationToken ct)
    {
        var l = await ms.GetLinkAsync(linkId, ct);
        if (l is null || l.ModuleId != moduleId)
        {
            throw new ServiceException<CmError>(CmError.NotFound);
        }
        return l;
    }

    /// <summary>Cập nhật tiêu đề hoặc URL của một liên kết.</summary>
    public async Task<ModuleLink> UpdateLinkAsync(string slug, Guid projectId, Guid moduleId, Guid linkId, Guid userId, string? title, string? url, CancellationToken ct)
    {
        var m = await GetAsync(slug, projectId, moduleId, userId, ct);
        var l = await ResolveLinkAsync(linkId, m.Id, ct);
        if (!string.IsNullOrEmpty(title))
        {
            l.Title = title;
        }
        if (!string.IsNullOrEmpty(url))
        {
            l.Url = url;
        }
        l.UpdatedById = userId;
        await ms.UpdateLinkAsync(l, ct);
        return l;
    }

    /// <summary>Xoá một liên kết thuộc module.</summary>
    public async Task DeleteLinkAsync(string slug, Guid projectId, Guid moduleId, Guid linkId, Guid userId, CancellationToken ct)
    {
        var m = await GetAsync(slug, projectId, moduleId, userId, ct);
        await ResolveLinkAsync(linkId, m.Id, ct);
        await ms.DeleteLinkAsync(linkId, ct);
    }
}
