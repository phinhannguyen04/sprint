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
    ViewsPagesService viewsPagesService,
    ILogger<QuickLinksController> logger
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê liên kết nhanh.</summary>
    [HttpGet("api/workspaces/{slug}/quick-links/")]
    public Task<IResult> ListQuickLinks([FromRoute] string slug) =>
        Run(logger, async () =>
        List(await viewsPagesService.ListLinksAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToJson()), "Failed to list quick links");

    /// <summary>API: tạo liên kết nhanh.</summary>
    [HttpPost("api/workspaces/{slug}/quick-links/")]
    public Task<IResult> CreateQuickLink([FromRoute] string slug) =>
        Run(logger, async () =>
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
        }, "Failed to create quick link");

    /// <summary>API: cập nhật liên kết nhanh.</summary>
    [HttpPatch("api/workspaces/{slug}/quick-links/{id}/")]
    public Task<IResult> UpdateQuickLink([FromRoute] string slug, [FromRoute] string id) =>
        Run(logger, async () =>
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
        }, "Failed to update quick link");

    /// <summary>API: xoá liên kết nhanh.</summary>
    [HttpDelete("api/workspaces/{slug}/quick-links/{id}/")]
    public Task<IResult> DeleteQuickLink([FromRoute] string slug, [FromRoute] string id) =>
        Run(logger, async () =>
        {
            if (!Guid.TryParse(id, out var lid))
            {
                return Err(400, "Invalid link id");
            }
            await viewsPagesService.DeleteLinkAsync(slug, lid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete quick link");
}
