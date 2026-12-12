using Devlane.Application.Projects;
using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

public sealed class EstimateService(ProjectService projects, IEstimateStore store)
{
    private static EeException NotFound => new(404, "Not found");

    /// <summary>Kiểm tra quyền truy cập project của người dùng.</summary>
    private async Task<ProjectAccess> AccessAsync(string slug, Guid projectId, Guid uid, CancellationToken ct) => await projects.GetWithRoleAsync(slug, projectId, uid, ct);

    /// <summary>Nạp danh sách điểm cho một bộ ước lượng.</summary>
    private async Task<Estimate> LoadAsync(Estimate e, CancellationToken ct)
    {
        e.Points = await store.ListPointsAsync(e.Id, ct);
        return e;
    }

    /// <summary>Liệt kê các bộ ước lượng của project kèm điểm.</summary>
    public async Task<List<Estimate>> ListAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, uid, ct);
        var list = await store.ListByProjectAsync(projectId, ct);
        foreach (var e in list)
        {
            await LoadAsync(e, ct);
        }
        return list;
    }

    /// <summary>Lấy một bộ ước lượng thuộc project kèm điểm.</summary>
    public async Task<Estimate> GetAsync(string slug, Guid projectId, Guid id, Guid uid, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, uid, ct);
        var e = await store.GetAsync(id, ct);
        if (e is null || e.ProjectId != projectId)
        {
            throw NotFound;
        }
        return await LoadAsync(e, ct);
    }

    /// <summary>Tạo bộ ước lượng mới cùng các điểm.</summary>
    public async Task<Estimate> CreateAsync(string slug, Guid projectId, Guid uid, string name, string description, string type, bool lastUsed,
        List<EstimatePointInput> points, CancellationToken ct)
    {
        var a = await AccessAsync(slug, projectId, uid, ct);
        var e = new Estimate
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            Type = type == "" ? "categories" : type,
            LastUsed = lastUsed,
            ProjectId = projectId,
            WorkspaceId = a.Workspace.Id,
            CreatedById = uid,
            UpdatedById = uid,
        };
        await store.CreateAsync(e, ct);
        await store.ReplacePointsAsync(e, points, uid, ct);
        if (lastUsed)
        {
            await store.ClearLastUsedExceptAsync(projectId, e.Id, ct);
        }
        return await LoadAsync(e, ct);
    }

    /// <summary>Cập nhật bộ ước lượng và các điểm của nó.</summary>
    public async Task<Estimate> UpdateAsync(string slug, Guid projectId, Guid id, Guid uid, string? name, string? description, string? type, bool? lastUsed,
        List<EstimatePointInput>? points, CancellationToken ct)
    {
        var e = await GetAsync(slug, projectId, id, uid, ct);
        if (name is not null)
        {
            e.Name = name;
        }
        if (description is not null)
        {
            e.Description = description;
        }
        if (!string.IsNullOrEmpty(type))
        {
            e.Type = type;
        }
        if (lastUsed is not null)
        {
            e.LastUsed = lastUsed.Value;
        }
        e.UpdatedById = uid;
        await store.UpdateAsync(e, ct);
        if (points is not null)
        {
            await store.ReplacePointsAsync(e, points, uid, ct);
        }
        if (lastUsed == true)
        {
            await store.ClearLastUsedExceptAsync(projectId, e.Id, ct);
        }
        return await LoadAsync(e, ct);
    }

    /// <summary>Xoá một bộ ước lượng.</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid id, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, id, uid, ct);
        await store.DeleteAsync(id, ct);
    }
}
