using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.ViewsPages;
using Devlane.Api.Errors;
using Devlane.Application.Users;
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
    ViewsPagesService viewsPagesService
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê view.</summary>
    [HttpGet("api/workspaces/{slug}/views/")]
    [ViewPageErrors("Failed to list views")]
    public async Task<IResult> ListViews([FromRoute] string slug) =>
        List(await viewsPagesService.ListViewsAsync(slug, QueryGuid(HttpContext, "project_id"), HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToResponse());

    /// <summary>API: tạo view.</summary>
    [HttpPost("api/workspaces/{slug}/views/")]
    [ViewPageErrors("Failed to create view", ProjectNotFoundAs404 = true)]
    public async Task<IResult> CreateView([FromRoute] string slug, [JsonBody] CreateViewRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        var pid = OptGuid(b.ProjectId, "project_id");
        if (string.IsNullOrEmpty(b.Name))
        {
            return Results.Json(new { error = "Invalid request", detail = RequiredName }, statusCode: 400);
        }
        var v = await viewsPagesService.CreateViewAsync(slug, pid, HttpContext.Me().Id, b.Name, b.Description ?? "", b.Query, b.Filters, b.DisplayFilters, b.DisplayProperties, HttpContext.RequestAborted);
        return Results.Json(v.ToResponse(), statusCode: 201);
    }

    /// <summary>API: liệt kê view được yêu thích.</summary>
    [HttpGet("api/workspaces/{slug}/views/favorites/")]
    [ViewPageErrors("Failed to list favorite views")]
    public async Task<IResult> ListFavoriteViews([FromRoute] string slug) =>
        List(await viewsPagesService.ListFavoriteViewsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), v => v.ToResponse());

    /// <summary>API: lấy một view.</summary>
    [HttpGet("api/workspaces/{slug}/views/{viewId}/")]
    [ViewPageErrors("Failed to get view")]
    public async Task<IResult> GetView([FromRoute] string slug, [RouteGuid("Invalid view ID")] Guid viewId) =>
        Results.Ok((await viewsPagesService.GetViewAsync(slug, viewId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: cập nhật view.</summary>
    [HttpPatch("api/workspaces/{slug}/views/{viewId}/")]
    [ViewPageErrors("Failed to update view")]
    public async Task<IResult> UpdateView([FromRoute] string slug, [RouteGuid("Invalid view ID")] Guid viewId, [JsonBody] UpdateViewRequest? b)
    {
        return Results.Ok((await viewsPagesService.UpdateViewAsync(slug, viewId, HttpContext.Me().Id, b?.Name ?? "", b?.Description ?? "", b?.Query, b?.Filters, b?.DisplayFilters, b?.DisplayProperties, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá view.</summary>
    [HttpDelete("api/workspaces/{slug}/views/{viewId}/")]
    [ViewPageErrors("Failed to delete view")]
    public async Task<IResult> DeleteView([FromRoute] string slug, [RouteGuid("Invalid view ID")] Guid viewId)
    {
        await viewsPagesService.DeleteViewAsync(slug, viewId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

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
    [ViewPageErrors("Failed to favorite view")]
    public async Task<IResult> FavoriteView([FromRoute] string slug, [RouteGuid("Invalid view ID")] Guid viewId)
    {
        await viewsPagesService.SetViewFavoriteAsync(slug, viewId, HttpContext.Me().Id, true, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: gỡ view khỏi mục yêu thích.</summary>
    [HttpDelete("api/workspaces/{slug}/views/{viewId}/favorite/")]
    [ViewPageErrors("Failed to remove favorite")]
    public async Task<IResult> UnfavoriteView([FromRoute] string slug, [RouteGuid("Invalid view ID")] Guid viewId)
    {
        await viewsPagesService.SetViewFavoriteAsync(slug, viewId, HttpContext.Me().Id, false, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
