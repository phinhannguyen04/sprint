using Devlane.Api.Errors;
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
public sealed class QuickLinksController(
    ViewsPagesService viewsPagesService
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê liên kết nhanh.</summary>
    [HttpGet("api/workspaces/{slug}/quick-links/")]
    [ViewPageErrors("Failed to list quick links")]
    public async Task<IResult> ListQuickLinks([FromRoute] string slug) =>
        List(await viewsPagesService.ListLinksAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToJson());

    /// <summary>API: tạo liên kết nhanh.</summary>
    [HttpPost("api/workspaces/{slug}/quick-links/")]
    [ViewPageErrors("Failed to create quick link")]
    public async Task<IResult> CreateQuickLink([FromRoute] string slug)
    {
        var b = await Body.ReadAsync(HttpContext);
        if (b is null)
        {
            return BadJson();
        }
        var title = b.Str("title") ?? "";
        var url = b.Str("url");
        var pid = OptGuid(b, "project_id");
        if (string.IsNullOrEmpty(url))
        {
            return Results.Json(new { error = "Invalid request", detail = "Key: 'URL' Error:Field validation for 'URL' failed on the 'required' tag" }, statusCode: 400);
        }
        var x = await viewsPagesService.CreateLinkAsync(slug, HttpContext.Me().Id, title, url, pid, HttpContext.RequestAborted);
        return Results.Json(x.ToJson(), statusCode: 201);
    }

    /// <summary>API: cập nhật liên kết nhanh.</summary>
    [HttpPatch("api/workspaces/{slug}/quick-links/{id}/")]
    [ViewPageErrors("Failed to update quick link")]
    public async Task<IResult> UpdateQuickLink([FromRoute] string slug, [FromRoute] string id)
    {
        if (!Guid.TryParse(id, out var lid))
        {
            return Err(400, "Invalid link id");
        }
        var b = await Body.ReadAsync(HttpContext);
        if (b is null)
        {
            return BadJson();
        }
        var x = await viewsPagesService.UpdateLinkAsync(slug, lid, HttpContext.Me().Id, b.Str("title") ?? "", b.Str("url") ?? "", HttpContext.RequestAborted);
        return Results.Ok(x.ToJson());
    }

    /// <summary>API: xoá liên kết nhanh.</summary>
    [HttpDelete("api/workspaces/{slug}/quick-links/{id}/")]
    [ViewPageErrors("Failed to delete quick link")]
    public async Task<IResult> DeleteQuickLink([FromRoute] string slug, [FromRoute] string id)
    {
        if (!Guid.TryParse(id, out var lid))
        {
            return Err(400, "Invalid link id");
        }
        await viewsPagesService.DeleteLinkAsync(slug, lid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
