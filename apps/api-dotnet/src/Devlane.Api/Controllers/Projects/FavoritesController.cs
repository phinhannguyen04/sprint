using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Projects;
using Devlane.Api.Errors;
using Devlane.Application.Projects;
using Devlane.Application.Users;
using Devlane.Domain.Projects;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.Projects;

[ApiController]
[Authorize]
public sealed class FavoritesController(
    IFavoriteStore favoriteStore,
    ProjectService projectService,
    FavoriteService favoriteService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê project được yêu thích.</summary>
    [HttpGet("api/users/me/favorite-projects/")]
    [ProjectErrors("Failed to load favorites")]
    public async Task<IResult> ListFavoriteProjects() =>
        Results.Ok(new { project_ids = (await favoriteStore.ListProjectIdsByUserAsync(HttpContext.Me().Id, HttpContext.RequestAborted)).Select(g => g.ToString()).ToList() });

    /// <summary>API: thêm project vào mục yêu thích.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/favorite")]
    [ProjectErrors("Failed to add favorite", NotFound = "Project not found")]
    public async Task<IResult> FavoriteProject([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        var p = await projectService.GetAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        await favoriteStore.AddProjectAsync(HttpContext.Me().Id, p.WorkspaceId, projectId, HttpContext.RequestAborted);
        return Results.Ok(new { project_id = projectId.ToString() });
    }

    /// <summary>API: gỡ project khỏi mục yêu thích.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/favorite")]
    [ProjectErrors("Failed to remove favorite", NotFound = "Project not found")]
    public async Task<IResult> UnfavoriteProject([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        await projectService.GetAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        await favoriteStore.RemoveProjectAsync(HttpContext.Me().Id, projectId, HttpContext.RequestAborted);
        return Results.Ok(new { message = "ok" });
    }

    /// <summary>API: liệt kê mục yêu thích.</summary>
    [HttpGet("api/workspaces/{slug}/favorites/")]
    [ProjectErrors("Favorites request failed")]
    [ErrorResponse(ProjectError.FavWorkspace, 404, "Not found")]
    [ErrorResponse(ProjectError.FavForbidden, 404, "Not found")]
    [ErrorResponse(ProjectError.FavNotFound, 404, "Not found")]
    [ErrorResponse(ProjectError.FavBadEntity, 400, "unsupported favorite entity type")]
    [ErrorResponse(ProjectError.FavBadParent, 400, "parent must be one of your folders")]
    [ErrorResponse(ProjectError.FavBadName, 400, "name is required")]
    public async Task<IResult> ListFavorites([FromRoute] string slug) =>
        List(await favoriteService.ListAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToResponse());

    /// <summary>API: tạo mục yêu thích hoặc thư mục.</summary>
    [HttpPost("api/workspaces/{slug}/favorites/")]
    [ProjectErrors("Favorites request failed")]
    [ErrorResponse(ProjectError.FavWorkspace, 404, "Not found")]
    [ErrorResponse(ProjectError.FavForbidden, 404, "Not found")]
    [ErrorResponse(ProjectError.FavNotFound, 404, "Not found")]
    [ErrorResponse(ProjectError.FavBadEntity, 400, "unsupported favorite entity type")]
    [ErrorResponse(ProjectError.FavBadParent, 400, "parent must be one of your folders")]
    [ErrorResponse(ProjectError.FavBadName, 400, "name is required")]
    public async Task<IResult> CreateFavorite([FromRoute] string slug, [JsonBody] CreateFavoriteRequest? b)
    {
        if (b is null)
        {
            return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
        }
        var uid = HttpContext.Me().Id;
        if (b.IsFolder == true)
        {
            return Results.Json((await favoriteService.CreateFolderAsync(slug, uid, b.Name ?? "", HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
        }
        if (!Guid.TryParse(b.EntityId, out var eid))
        {
            return Err(400, "Invalid entity_id");
        }
        if (!Guid.TryParse(b.ProjectId, out var pid))
        {
            return Err(400, "Invalid project_id");
        }
        var fav = await favoriteService.AddEntityAsync(slug, uid, b.EntityType ?? "", eid, pid, b.Name ?? "", HttpContext.RequestAborted);
        return Results.Json(fav.ToResponse(), statusCode: 201);
    }

    /// <summary>API: cập nhật mục yêu thích.</summary>
    [HttpPatch("api/workspaces/{slug}/favorites/{favId}/")]
    [ProjectErrors("Favorites request failed")]
    [ErrorResponse(ProjectError.FavWorkspace, 404, "Not found")]
    [ErrorResponse(ProjectError.FavForbidden, 404, "Not found")]
    [ErrorResponse(ProjectError.FavNotFound, 404, "Not found")]
    [ErrorResponse(ProjectError.FavBadEntity, 400, "unsupported favorite entity type")]
    [ErrorResponse(ProjectError.FavBadParent, 400, "parent must be one of your folders")]
    [ErrorResponse(ProjectError.FavBadName, 400, "name is required")]
    public async Task<IResult> UpdateFavorite([FromRoute] string slug, [RouteGuid("Invalid favorite ID")] Guid favId, [JsonBody] UpdateFavoriteRequest? b)
    {
        if (b is null)
        {
            return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
        }
        Guid? parentId = null;
        if (!string.IsNullOrEmpty(b.ParentId))
        {
            if (!Guid.TryParse(b.ParentId, out var g))
            {
                return Err(400, "Invalid parent_id");
            }
            parentId = g;
        }
        var fav = await favoriteService.UpdateAsync(slug, HttpContext.Me().Id, favId, b.Name, b.ParentId is not null, parentId, b.SortOrder, HttpContext.RequestAborted);
        return Results.Ok(fav.ToResponse());
    }

    /// <summary>API: xoá mục yêu thích.</summary>
    [HttpDelete("api/workspaces/{slug}/favorites/{favId}/")]
    [ProjectErrors("Favorites request failed")]
    [ErrorResponse(ProjectError.FavWorkspace, 404, "Not found")]
    [ErrorResponse(ProjectError.FavForbidden, 404, "Not found")]
    [ErrorResponse(ProjectError.FavNotFound, 404, "Not found")]
    [ErrorResponse(ProjectError.FavBadEntity, 400, "unsupported favorite entity type")]
    [ErrorResponse(ProjectError.FavBadParent, 400, "parent must be one of your folders")]
    [ErrorResponse(ProjectError.FavBadName, 400, "name is required")]
    public async Task<IResult> DeleteFavorite([FromRoute] string slug, [RouteGuid("Invalid favorite ID")] Guid favId)
    {
        await favoriteService.DeleteAsync(slug, HttpContext.Me().Id, favId, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
