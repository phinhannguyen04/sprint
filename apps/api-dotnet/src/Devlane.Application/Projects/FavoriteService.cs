using Devlane.Application.Common;
using Devlane.Application.Workspaces;
using Devlane.Domain.Projects;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Projects;

/// <summary>Mục yêu thích: cycle, module, thư mục và project.</summary>
public sealed class FavoriteService(IFavoriteStore favs, ProjectService projects, WorkspaceService wss)
{
    /// <summary>Lấy workspace của người dùng, chuyển lỗi sang lỗi mục yêu thích.</summary>
    private async Task<Workspace> WorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        try
        {
            return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace;
        }
        catch (ServiceException<WsError> e) when (e.Code == WsError.NotFound)
        {
            throw new ServiceException<ProjectError>(ProjectError.FavWorkspace);
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<ProjectError>(ProjectError.FavForbidden);
        }
    }

    /// <summary>Liệt kê mục yêu thích của người dùng trong workspace.</summary>
    public async Task<IReadOnlyList<UserFavorite>> ListAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await WorkspaceAsync(slug, userId, ct);
        return await favs.ListByUserAndWorkspaceAsync(userId, w.Id, ct);
    }

    /// <summary>Thêm cycle hoặc module vào mục yêu thích.</summary>
    public async Task<UserFavorite> AddEntityAsync(string slug, Guid userId, string entityType, Guid entityId, Guid projectId, string name, CancellationToken ct)
    {
        if (entityType is not (FavoriteTypes.TypeCycle or FavoriteTypes.TypeModule))
        {
            throw new ServiceException<ProjectError>(ProjectError.FavBadEntity);
        }
        name = name.Trim();
        if (name == "")
        {
            throw new ServiceException<ProjectError>(ProjectError.FavBadName);
        }
        var w = await WorkspaceAsync(slug, userId, ct);
        try
        {
            await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        }
        catch (ServiceException<ProjectError> e) when (e.Code is ProjectError.NotFound or ProjectError.Forbidden)
        {
            throw new ServiceException<ProjectError>(ProjectError.FavForbidden);
        }
        return await favs.AddEntityAsync(new UserFavorite
        {
            Name = name,
            Type = entityType,
            EntityType = entityType,
            EntityIdentifier = entityId,
            WorkspaceId = w.Id,
            ProjectId = projectId,
            UserId = userId,
            CreatedById = userId,
            UpdatedById = userId,
        }, ct);
    }

    /// <summary>Gỡ cycle hoặc module khỏi mục yêu thích.</summary>
    public async Task RemoveEntityAsync(string slug, Guid userId, string entityType, Guid entityId, CancellationToken ct)
    {
        if (entityType is not (FavoriteTypes.TypeCycle or FavoriteTypes.TypeModule))
        {
            throw new ServiceException<ProjectError>(ProjectError.FavBadEntity);
        }
        await WorkspaceAsync(slug, userId, ct);
        await favs.RemoveEntityAsync(userId, entityType, entityId, ct);
    }

    /// <summary>Tạo thư mục mục yêu thích.</summary>
    public async Task<UserFavorite> CreateFolderAsync(string slug, Guid userId, string name, CancellationToken ct)
    {
        name = name.Trim();
        if (name == "")
        {
            throw new ServiceException<ProjectError>(ProjectError.FavBadName);
        }
        var w = await WorkspaceAsync(slug, userId, ct);
        return await favs.CreateFolderAsync(new UserFavorite { Name = name, WorkspaceId = w.Id, UserId = userId, CreatedById = userId, UpdatedById = userId }, ct);
    }

    /// <summary>Cập nhật tên, thư mục cha hoặc thứ tự của mục yêu thích.</summary>
    public async Task<UserFavorite> UpdateAsync(string slug, Guid userId, Guid id, string? name, bool parentSet, Guid? parentId, double? sortOrder, CancellationToken ct)
    {
        await WorkspaceAsync(slug, userId, ct);
        _ = await favs.GetOwnedByIdAsync(userId, id, ct) ?? throw new ServiceException<ProjectError>(ProjectError.FavNotFound);
        var fields = new Dictionary<string, object?>();
        if (name is not null)
        {
            fields["name"] = name;
        }
        if (parentSet)
        {
            if (parentId is { } pid)
            {
                if (pid == id)
                {
                    throw new ServiceException<ProjectError>(ProjectError.FavBadParent);
                }
                var parent = await favs.GetOwnedByIdAsync(userId, pid, ct);
                if (parent is null || !parent.IsFolder)
                {
                    throw new ServiceException<ProjectError>(ProjectError.FavBadParent);
                }
            }
            fields["parent_id"] = parentId?.ToString();
        }
        if (sortOrder is { } so)
        {
            fields["sort_order"] = so;
        }
        await favs.UpdateOwnedAsync(userId, id, fields, ct);
        return (await favs.GetOwnedByIdAsync(userId, id, ct))!;
    }

    /// <summary>Xoá một mục yêu thích của người dùng.</summary>
    public async Task DeleteAsync(string slug, Guid userId, Guid id, CancellationToken ct)
    {
        await WorkspaceAsync(slug, userId, ct);
        _ = await favs.GetOwnedByIdAsync(userId, id, ct) ?? throw new ServiceException<ProjectError>(ProjectError.FavNotFound);
        await favs.DeleteOwnedAsync(userId, id, ct);
    }
}
