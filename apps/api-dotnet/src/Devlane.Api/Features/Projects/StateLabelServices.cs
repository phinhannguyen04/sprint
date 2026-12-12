using Devlane.Api.Models;
using Devlane.Api.Services;

namespace Devlane.Api.Features.Projects;

/// <summary>Port of service.StateService.</summary>
public sealed class StateService(StateStore ss, ProjectService projects)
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

    private Task<ProjectAccess> Access(string slug, Guid projectId, Guid userId, CancellationToken ct) =>
        projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true);

    public async Task<IReadOnlyList<ProjectState>> ListAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var list = await ss.ListByProjectAsync(projectId, ct);
        if (list.Count > 0) return list;
        await EnsureDefaultsAsync(projectId, a.Workspace.Id, ct);
        return await ss.ListByProjectAsync(projectId, ct);
    }

    private async Task EnsureDefaultsAsync(Guid projectId, Guid workspaceId, CancellationToken ct)
    {
        if ((await ss.ListByProjectAsync(projectId, ct)).Count > 0) return;
        foreach (var d in Defaults)
            await ss.RestoreOrCreateByNameAndProjectAsync(new ProjectState
            {
                Id = Guid.NewGuid(), Name = d.Name, Color = d.Color, Sequence = d.Sequence, Group = d.Group, Default = d.IsDefault,
                ProjectId = projectId, WorkspaceId = workspaceId,
            }, ct);
    }

    /// <summary>Seeds the default workflow states for a project that has none.</summary>
    public async Task EnsureDefaultStatesAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        await EnsureDefaultsAsync(projectId, a.Workspace.Id, ct);
    }

    public async Task<ProjectState> CreateAsync(string slug, Guid projectId, Guid userId, string name, string color, string group, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var st = new ProjectState
        {
            Id = Guid.NewGuid(), Name = name, Color = color == "" ? "#0d0d0d" : color, Group = group == "" ? "backlog" : group,
            ProjectId = projectId, WorkspaceId = a.Workspace.Id,
        };
        await ss.CreateAsync(st, ct);
        return st;
    }

    public async Task<ProjectState> GetByIdAsync(string slug, Guid projectId, Guid stateId, Guid userId, CancellationToken ct)
    {
        await Access(slug, projectId, userId, ct);
        var st = await ss.GetByIdAsync(stateId, ct);
        if (st is null || st.ProjectId != projectId) throw new ProjectException(ProjectError.StateNotFound);
        return st;
    }

    public async Task<ProjectState> UpdateAsync(string slug, Guid projectId, Guid stateId, Guid userId,
        string? name, string? color, string? group, double? sequence, bool? isDefault, CancellationToken ct)
    {
        var st = await GetByIdAsync(slug, projectId, stateId, userId, ct);
        var changed = new Dictionary<string, object?>();
        if (name is not null) { st.Name = name; changed["name"] = name; }
        if (color is not null) { st.Color = color; changed["color"] = color; }
        if (group is not null)
        {
            if (!ValidGroups.Contains(group)) throw new ProjectException(ProjectError.InvalidStateGroup);
            st.Group = group; changed["group"] = group;
        }
        if (sequence is { } seq) { st.Sequence = seq; changed["sequence"] = seq; }
        if (isDefault == false) { st.Default = false; changed["default"] = false; }
        await ss.UpdateFieldsAsync(stateId, changed, ct);
        if (isDefault == true)
        {
            await ss.SetDefaultAsync(projectId, stateId, ct);
            st.Default = true;
        }
        return st;
    }

    public async Task ReorderAsync(string slug, Guid projectId, Guid userId, IReadOnlyList<StateSequence> items, CancellationToken ct)
    {
        await Access(slug, projectId, userId, ct);
        await ss.ReorderSequencesAsync(projectId, items, ct);
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid stateId, Guid userId, CancellationToken ct)
    {
        await GetByIdAsync(slug, projectId, stateId, userId, ct);
        await ss.SoftDeleteAsync(stateId, ct);
    }
}

/// <summary>Port of service.LabelService.</summary>
public sealed class LabelService(LabelStore ls, ProjectService projects)
{
    private Task<ProjectAccess> Access(string slug, Guid projectId, Guid userId, CancellationToken ct) =>
        projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true);

    public async Task<IReadOnlyList<ProjectLabel>> ListByProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await Access(slug, projectId, userId, ct);
        return await ls.ListByProjectAsync(projectId, ct);
    }

    public async Task<ProjectLabel> CreateAsync(string slug, Guid projectId, Guid userId, string name, string color, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var l = new ProjectLabel { Id = Guid.NewGuid(), Name = name, Color = color, ProjectId = projectId, WorkspaceId = a.Workspace.Id };
        await ls.CreateAsync(l, ct);
        return l;
    }

    public async Task<ProjectLabel> GetByIdAsync(string slug, Guid projectId, Guid labelId, Guid userId, CancellationToken ct)
    {
        var a = await Access(slug, projectId, userId, ct);
        var l = await ls.GetByIdAsync(labelId, ct);
        // Workspace match protects workspace-level labels (ProjectId == null) as well.
        if (l is null || l.WorkspaceId != a.Workspace.Id || (l.ProjectId is { } pid && pid != projectId)) throw new ProjectException(ProjectError.LabelNotFound);
        return l;
    }

    public async Task<ProjectLabel> UpdateAsync(string slug, Guid projectId, Guid labelId, Guid userId, string? name, string? color, CancellationToken ct)
    {
        var l = await GetByIdAsync(slug, projectId, labelId, userId, ct);
        if (name is not null) l.Name = name;
        if (color is not null) l.Color = color;
        await ls.UpdateAsync(l, ct);
        return l;
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid labelId, Guid userId, CancellationToken ct)
    {
        await GetByIdAsync(slug, projectId, labelId, userId, ct);
        await ls.SoftDeleteAsync(labelId, ct);
    }
}

/// <summary>Port of service.FavoriteService (cycle/module favorites + folders) plus project favorites.</summary>
public sealed class FavoriteService(FavoriteStore favs, ProjectService projects, WorkspaceService wss)
{
    private async Task<Workspace> WorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        try { return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace; }
        catch (WorkspaceException e) when (e.Code == WsError.NotFound) { throw new ProjectException(ProjectError.FavWorkspace); }
        catch (WorkspaceException) { throw new ProjectException(ProjectError.FavForbidden); }
    }

    public async Task<IReadOnlyList<UserFavorite>> ListAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await WorkspaceAsync(slug, userId, ct);
        return await favs.ListByUserAndWorkspaceAsync(userId, w.Id, ct);
    }

    public async Task<UserFavorite> AddEntityAsync(string slug, Guid userId, string entityType, Guid entityId, Guid projectId, string name, CancellationToken ct)
    {
        if (entityType is not (FavoriteStore.TypeCycle or FavoriteStore.TypeModule)) throw new ProjectException(ProjectError.FavBadEntity);
        name = name.Trim();
        if (name == "") throw new ProjectException(ProjectError.FavBadName);
        var w = await WorkspaceAsync(slug, userId, ct);
        try { await projects.GetWithRoleAsync(slug, projectId, userId, ct); }
        catch (ProjectException e) when (e.Code is ProjectError.NotFound or ProjectError.Forbidden) { throw new ProjectException(ProjectError.FavForbidden); }
        return await favs.AddEntityAsync(new UserFavorite
        {
            Name = name, Type = entityType, EntityType = entityType, EntityIdentifier = entityId, WorkspaceId = w.Id, ProjectId = projectId,
            UserId = userId, CreatedById = userId, UpdatedById = userId,
        }, ct);
    }

    public async Task RemoveEntityAsync(string slug, Guid userId, string entityType, Guid entityId, CancellationToken ct)
    {
        if (entityType is not (FavoriteStore.TypeCycle or FavoriteStore.TypeModule)) throw new ProjectException(ProjectError.FavBadEntity);
        await WorkspaceAsync(slug, userId, ct);
        await favs.RemoveEntityAsync(userId, entityType, entityId, ct);
    }

    public async Task<UserFavorite> CreateFolderAsync(string slug, Guid userId, string name, CancellationToken ct)
    {
        name = name.Trim();
        if (name == "") throw new ProjectException(ProjectError.FavBadName);
        var w = await WorkspaceAsync(slug, userId, ct);
        return await favs.CreateFolderAsync(new UserFavorite { Name = name, WorkspaceId = w.Id, UserId = userId, CreatedById = userId, UpdatedById = userId }, ct);
    }

    public async Task<UserFavorite> UpdateAsync(string slug, Guid userId, Guid id, string? name, bool parentSet, Guid? parentId, double? sortOrder, CancellationToken ct)
    {
        await WorkspaceAsync(slug, userId, ct);
        _ = await favs.GetOwnedByIdAsync(userId, id, ct) ?? throw new ProjectException(ProjectError.FavNotFound);
        var fields = new Dictionary<string, object?>();
        if (name is not null) fields["name"] = name;
        if (parentSet)
        {
            if (parentId is { } pid)
            {
                if (pid == id) throw new ProjectException(ProjectError.FavBadParent);
                var parent = await favs.GetOwnedByIdAsync(userId, pid, ct);
                if (parent is null || !parent.IsFolder) throw new ProjectException(ProjectError.FavBadParent);
            }
            fields["parent_id"] = parentId?.ToString();
        }
        if (sortOrder is { } so) fields["sort_order"] = so;
        await favs.UpdateOwnedAsync(userId, id, fields, ct);
        return (await favs.GetOwnedByIdAsync(userId, id, ct))!;
    }

    public async Task DeleteAsync(string slug, Guid userId, Guid id, CancellationToken ct)
    {
        await WorkspaceAsync(slug, userId, ct);
        _ = await favs.GetOwnedByIdAsync(userId, id, ct) ?? throw new ProjectException(ProjectError.FavNotFound);
        await favs.DeleteOwnedAsync(userId, id, ct);
    }
}
