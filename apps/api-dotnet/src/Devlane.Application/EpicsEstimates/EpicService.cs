using Devlane.Application.Projects;
using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

public sealed class EpicService(ProjectService projects, IEpicStore store, IssueSideEffects effects)
{
    private static EeException NotFound => new(404, "Not found");
    private static EeException Failed(string what) => new(500, what);

    public async Task<IReadOnlyList<EpicIssue>> ListAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        return await store.ListEpicsAsync(projectId, ct);
    }

    public async Task<Dictionary<Guid, Dictionary<string, int>>> ProgressAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var dist = await store.ProgressAsync(projectId, ct);
        foreach (var m in dist.Values) m["total"] = m.Values.Sum();
        return dist;
    }

    private async Task ValidateAsync(ProjectAccess a, Guid? stateId, IEnumerable<Guid>? labels, IEnumerable<Guid>? assignees, string fail, CancellationToken ct)
    {
        if (stateId is not null && !await store.StateInProjectAsync(stateId.Value, a.Project.Id, ct)) throw Failed(fail);
        foreach (var l in labels ?? []) if (!await store.LabelInProjectAsync(l, a.Project.Id, ct)) throw Failed(fail);
        foreach (var u in assignees ?? []) if (!await store.IsWorkspaceMemberAsync(a.Workspace.Id, u, ct)) throw Failed(fail);
    }

    public async Task<EpicIssue> CreateAsync(string slug, Guid projectId, Guid uid, string name, string description, string priority, Guid? stateId,
        List<Guid> assignees, List<Guid> labels, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        await ValidateAsync(a, stateId, labels, assignees, "Failed to create epic", ct);
        var e = new EpicIssue
        {
            Id = Guid.NewGuid(),
            Name = name,
            ProjectId = projectId,
            WorkspaceId = a.Workspace.Id,
            CreatedById = uid,
            DescriptionHtml = description,
            Priority = priority,
            StateId = stateId ?? await store.DefaultStateAsync(projectId, ct),
            AssigneeIds = assignees,
            LabelIds = labels,
        };
        var created = await store.CreateAsync(e, ct);
        await effects.CreatedAsync(created.Id, uid, assignees, ct);
        return created;
    }

    public async Task<EpicIssue> GetAsync(string slug, Guid projectId, Guid epicId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var e = await store.GetAsync(epicId, ct);
        if (e is null || e.ProjectId != projectId || !e.IsEpic) throw NotFound;
        return e;
    }

    public async Task<EpicIssue> UpdateAsync(string slug, Guid projectId, Guid epicId, Guid uid, string? name, string? priority, string? description,
        Guid? stateId, List<Guid>? assignees, List<Guid>? labels, CancellationToken ct)
    {
        var e = await GetAsync(slug, projectId, epicId, uid, ct);
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        await ValidateAsync(a, stateId, labels, assignees, "Failed to update epic", ct);
        var before = await effects.SnapshotAsync(epicId, ct);
        var oldAssignees = before is null ? [] : (await effects.SnapshotAssigneesAsync(epicId, ct));
        await store.UpdateAsync(e, uid, name, priority, description, description is not null, stateId, assignees, labels, ct);
        if (before is not null) await effects.UpdatedAsync(before, uid, assignees, oldAssignees, ct);
        return (await store.GetAsync(epicId, ct)) ?? throw NotFound;
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid epicId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        var before = await effects.SnapshotAsync(epicId, ct);
        await store.SoftDeleteAsync(epicId, ct);
        if (before is not null) await effects.DeletedAsync(before, ct);
    }

    public async Task<IReadOnlyList<EpicIssue>> ListChildrenAsync(string slug, Guid projectId, Guid epicId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        return await store.ListChildrenAsync(epicId, ct);
    }

    private async Task<EpicIssue> IssueAsync(Guid projectId, Guid issueId, CancellationToken ct)
    {
        var i = await store.GetAsync(issueId, ct);
        if (i is null || i.ProjectId != projectId) throw NotFound;
        return i;
    }

    public async Task AddIssueAsync(string slug, Guid projectId, Guid epicId, Guid issueId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        await IssueAsync(projectId, issueId, ct);
        await store.SetParentAsync(issueId, epicId, uid, ct);
    }

    public async Task RemoveIssueAsync(string slug, Guid projectId, Guid epicId, Guid issueId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        var i = await IssueAsync(projectId, issueId, ct);
        if (i.ParentId != epicId) throw NotFound;
        await store.SetParentAsync(issueId, null, uid, ct);
    }
}
