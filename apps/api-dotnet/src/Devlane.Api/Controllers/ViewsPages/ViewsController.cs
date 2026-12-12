using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.ViewsPages;
using Devlane.Domain.Users;
using Devlane.Domain.ViewsPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.ViewsPages;

[ApiController]
[Authorize]
public sealed class ViewsController(
    ViewsPagesService viewsPagesService,
    ILogger<ViewsController> logger
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê view.</summary>
    [HttpGet("api/workspaces/{slug}/views/")]
    public Task<IResult> ListViews([FromRoute] string slug) =>
        Run(logger, async () =>
        List(await viewsPagesService.ListViewsAsync(slug, QueryGuid(HttpContext, "project_id"), HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToJson()), "Failed to list views");

    /// <summary>API: tạo view.</summary>
    [HttpPost("api/workspaces/{slug}/views/")]
    public Task<IResult> CreateView([FromRoute] string slug) =>
        Run(logger, async () =>
        {
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return BadJson();
            }
            var name = b.Str("name");
            var desc = b.Str("description") ?? "";
            var pid = OptGuid(b, "project_id");
            var q = b.Obj("query");
            var f = b.Obj("filters");
            var df = b.Obj("display_filters");
            var dp = b.Obj("display_properties");
            if (string.IsNullOrEmpty(name))
            {
                return Results.Json(new { error = "Invalid request", detail = RequiredName }, statusCode: 400);
            }
            var v = await viewsPagesService.CreateViewAsync(slug, pid, HttpContext.Me().Id, name, desc, q, f, df, dp, HttpContext.RequestAborted);
            return Results.Json(v.ToJson(), statusCode: 201);
        }, "Failed to create view", true);

    /// <summary>API: liệt kê view được yêu thích.</summary>
    [HttpGet("api/workspaces/{slug}/views/favorites/")]
    public Task<IResult> ListFavoriteViews([FromRoute] string slug) =>
        Run(logger, async () =>
        List(await viewsPagesService.ListFavoriteViewsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToJson()), "Failed to list favorite views");

    /// <summary>API: lấy một view.</summary>
    [HttpGet("api/workspaces/{slug}/views/{viewId}/")]
    public Task<IResult> GetView([FromRoute] string slug, [FromRoute] string viewId) =>
        Run(logger, async () =>
        !Guid.TryParse(viewId, out var id) ? Err(400, "Invalid view ID")
        : Results.Ok((await viewsPagesService.GetViewAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Failed to get view");

    /// <summary>API: cập nhật view.</summary>
    [HttpPatch("api/workspaces/{slug}/views/{viewId}/")]
    public Task<IResult> UpdateView([FromRoute] string slug, [FromRoute] string viewId) =>
        Run(logger, async () =>
        {
            if (!Guid.TryParse(viewId, out var id))
            {
                return Err(400, "Invalid view ID");
            }
            var b = await Body.ReadAsync(HttpContext);
            string name = "", desc = "";
            JsonObject? q = null, f = null, df = null, dp = null;
            if (b is not null)
            {
                name = b.TryStr("name") ?? "";
                desc = b.TryStr("description") ?? "";
                q = Lenient(b, "query");
                f = Lenient(b, "filters");
                df = Lenient(b, "display_filters");
                dp = Lenient(b, "display_properties");
            }
            return Results.Ok((await viewsPagesService.UpdateViewAsync(slug, id, HttpContext.Me().Id, name, desc, q, f, df, dp, HttpContext.RequestAborted)).ToJson());
        }, "Failed to update view");

    /// <summary>API: xoá view.</summary>
    [HttpDelete("api/workspaces/{slug}/views/{viewId}/")]
    public Task<IResult> DeleteView([FromRoute] string slug, [FromRoute] string viewId) =>
        Run(logger, async () =>
        {
            if (!Guid.TryParse(viewId, out var id))
            {
                return Err(400, "Invalid view ID");
            }
            await viewsPagesService.DeleteViewAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete view");

    /// <summary>API: từ chối GET trên đường dẫn yêu thích với mã 405.</summary>
    [HttpGet("api/workspaces/{slug}/views/{viewId}/favorite/")]
    public IResult RejectFavoriteGet()
    {
        Response.Headers["Allow"] = "POST, DELETE";
        return Results.Json(new
        {
            error = "Method not allowed",
            detail = "Use POST (while signed in) to favorite this view or DELETE to unfavorite it. Opening this URL in a tab sends GET, which does not change favorites.",
        }, statusCode: 405);
    }

    /// <summary>API: thêm view vào mục yêu thích.</summary>
    [HttpPost("api/workspaces/{slug}/views/{viewId}/favorite/")]
    public Task<IResult> FavoriteView([FromRoute] string slug, [FromRoute] string viewId) =>
        Run(logger, async () =>
        {
            if (!Guid.TryParse(viewId, out var id))
            {
                return Err(400, "Invalid view ID");
            }
            await viewsPagesService.SetViewFavoriteAsync(slug, id, HttpContext.Me().Id, true, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to favorite view");

    /// <summary>API: gỡ view khỏi mục yêu thích.</summary>
    [HttpDelete("api/workspaces/{slug}/views/{viewId}/favorite/")]
    public Task<IResult> UnfavoriteView([FromRoute] string slug, [FromRoute] string viewId) =>
        Run(logger, async () =>
        {
            if (!Guid.TryParse(viewId, out var id))
            {
                return Err(400, "Invalid view ID");
            }
            await viewsPagesService.SetViewFavoriteAsync(slug, id, HttpContext.Me().Id, false, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove favorite");
}
