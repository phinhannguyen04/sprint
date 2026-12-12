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
public sealed class QuickLinksController(
    ViewsPagesService viewsPagesService
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê liên kết nhanh.</summary>
    [HttpGet("api/workspaces/{slug}/quick-links/")]
    [ViewPageErrors("Failed to list quick links")]
    public async Task<IResult> ListQuickLinks([FromRoute] string slug) =>
        List(await viewsPagesService.ListLinksAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToResponse());

    /// <summary>API: tạo liên kết nhanh.</summary>
    [HttpPost("api/workspaces/{slug}/quick-links/")]
    [ViewPageErrors("Failed to create quick link")]
    public async Task<IResult> CreateQuickLink([FromRoute] string slug, [JsonBody] CreateQuickLinkRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        var pid = OptGuid(b.ProjectId, "project_id");
        if (string.IsNullOrEmpty(b.Url))
        {
            return Results.Json(new { error = "Invalid request", detail = "url is required" }, statusCode: 400);
        }
        var x = await viewsPagesService.CreateLinkAsync(slug, HttpContext.Me().Id, b.Title ?? "", b.Url, pid, HttpContext.RequestAborted);
        return Results.Json(x.ToResponse(), statusCode: 201);
    }

    /// <summary>API: cập nhật liên kết nhanh.</summary>
    [HttpPatch("api/workspaces/{slug}/quick-links/{id}/")]
    [ViewPageErrors("Failed to update quick link")]
    public async Task<IResult> UpdateQuickLink([FromRoute] string slug, [RouteGuid("Invalid link id")] Guid id, [JsonBody] UpdateQuickLinkRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        var x = await viewsPagesService.UpdateLinkAsync(slug, id, HttpContext.Me().Id, b.Title ?? "", b.Url ?? "", HttpContext.RequestAborted);
        return Results.Ok(x.ToResponse());
    }

    /// <summary>API: xoá liên kết nhanh.</summary>
    [HttpDelete("api/workspaces/{slug}/quick-links/{id}/")]
    [ViewPageErrors("Failed to delete quick link")]
    public async Task<IResult> DeleteQuickLink([FromRoute] string slug, [RouteGuid("Invalid link id")] Guid id)
    {
        await viewsPagesService.DeleteLinkAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
