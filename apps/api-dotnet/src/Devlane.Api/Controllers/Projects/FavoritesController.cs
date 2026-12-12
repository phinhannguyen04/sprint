using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.Projects;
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
    public Task<IResult> ListFavoriteProjects() =>
        Run(async () =>
        Results.Ok(new { project_ids = (await favoriteStore.ListProjectIdsByUserAsync(HttpContext.Me().Id, HttpContext.RequestAborted)).Select(g => g.ToString()).ToList() }),
        "Failed to load favorites");

    /// <summary>API: thêm project vào mục yêu thích.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/favorite")]
    public Task<IResult> FavoriteProject([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var p = await projectService.GetAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
            await favoriteStore.AddProjectAsync(HttpContext.Me().Id, p.WorkspaceId, pid, HttpContext.RequestAborted);
            return Results.Ok(new { project_id = pid.ToString() });
        }, "Failed to add favorite", Nf("Project not found"));

    /// <summary>API: gỡ project khỏi mục yêu thích.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/favorite")]
    public Task<IResult> UnfavoriteProject([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            await projectService.GetAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
            await favoriteStore.RemoveProjectAsync(HttpContext.Me().Id, pid, HttpContext.RequestAborted);
            return Results.Ok(new { message = "ok" });
        }, "Failed to remove favorite", Nf("Project not found"));

    /// <summary>API: liệt kê mục yêu thích.</summary>
    [HttpGet("api/workspaces/{slug}/favorites/")]
    public Task<IResult> ListFavorites([FromRoute] string slug) =>
        Run(async () =>
        List(await favoriteService.ListAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToJson()), "Favorites request failed", FavMap);

    /// <summary>API: tạo mục yêu thích hoặc thư mục.</summary>
    [HttpPost("api/workspaces/{slug}/favorites/")]
    public Task<IResult> CreateFavorite([FromRoute] string slug) =>
        Run(async () =>
        {
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
            }
            var uid = HttpContext.Me().Id;
            if (b.Bool("is_folder") == true)
            {
                return Results.Json((await favoriteService.CreateFolderAsync(slug, uid, b.Str("name") ?? "", HttpContext.RequestAborted)).ToJson(), statusCode: 201);
            }
            if (!Guid.TryParse(b.Str("entity_id"), out var eid))
            {
                return Err(400, "Invalid entity_id");
            }
            if (!Guid.TryParse(b.Str("project_id"), out var pid))
            {
                return Err(400, "Invalid project_id");
            }
            var fav = await favoriteService.AddEntityAsync(slug, uid, b.Str("entity_type") ?? "", eid, pid, b.Str("name") ?? "", HttpContext.RequestAborted);
            return Results.Json(fav.ToJson(), statusCode: 201);
        }, "Favorites request failed", FavMap);

    /// <summary>API: cập nhật mục yêu thích.</summary>
    [HttpPatch("api/workspaces/{slug}/favorites/{favId}/")]
    public Task<IResult> UpdateFavorite([FromRoute] string slug, [FromRoute] string favId) =>
        Run(async () =>
        {
            if (!Guid.TryParse(favId, out var id))
            {
                return Err(400, "Invalid favorite ID");
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
            }
            var parent = b.Str("parent_id");
            Guid? parentId = null;
            if (!string.IsNullOrEmpty(parent))
            {
                parentId = Guid.TryParse(parent, out var g) ? g : null;
            }
            if (!string.IsNullOrEmpty(parent) && parentId is null)
            {
                return Err(400, "Invalid parent_id");
            }
            var fav = await favoriteService.UpdateAsync(slug, HttpContext.Me().Id, id, b.Str("name"), parent is not null, parentId, b.Dbl("sort_order"), HttpContext.RequestAborted);
            return Ok(fav.ToJson());
        }, "Favorites request failed", FavMap);

    /// <summary>API: xoá mục yêu thích.</summary>
    [HttpDelete("api/workspaces/{slug}/favorites/{favId}/")]
    public Task<IResult> DeleteFavorite([FromRoute] string slug, [FromRoute] string favId) =>
        Run(async () =>
        {
            if (!Guid.TryParse(favId, out var id))
            {
                return Err(400, "Invalid favorite ID");
            }
            await favoriteService.DeleteAsync(slug, HttpContext.Me().Id, id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Favorites request failed", FavMap);
}
