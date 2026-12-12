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
public sealed class StickiesController(
    ViewsPagesService viewsPagesService,
    ILogger<StickiesController> logger
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê sticky.</summary>
    [HttpGet("api/workspaces/{slug}/stickies/")]
    public Task<IResult> ListStickies([FromRoute] string slug) =>
        Run(logger, async () =>
        List(await viewsPagesService.ListStickiesAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToJson()), "Failed to list stickies");

    /// <summary>API: tạo sticky.</summary>
    [HttpPost("api/workspaces/{slug}/stickies/")]
    public Task<IResult> CreateSticky([FromRoute] string slug) =>
        Run(logger, async () =>
        {
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return BadJson();
            }
            var x = await viewsPagesService.CreateStickyAsync(slug, HttpContext.Me().Id, b.Str("name") ?? "", b.Str("description") ?? "", b.Str("color") ?? "", HttpContext.RequestAborted);
            return Results.Json(x.ToJson(), statusCode: 201);
        }, "Failed to create sticky");

    /// <summary>API: cập nhật sticky.</summary>
    [HttpPatch("api/workspaces/{slug}/stickies/{id}/")]
    public Task<IResult> UpdateSticky([FromRoute] string slug, [FromRoute] string id) =>
        Run(logger, async () =>
        {
            if (!Guid.TryParse(id, out var sid))
            {
                return Err(400, "Invalid sticky id");
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return BadJson();
            }
            var x = await viewsPagesService.UpdateStickyAsync(slug, sid, HttpContext.Me().Id, b.Str("name") ?? "", b.Str("description") ?? "", b.Str("color") ?? "", HttpContext.RequestAborted);
            return Results.Ok(x.ToJson());
        }, "Failed to update sticky");

    /// <summary>API: xoá sticky.</summary>
    [HttpDelete("api/workspaces/{slug}/stickies/{id}/")]
    public Task<IResult> DeleteSticky([FromRoute] string slug, [FromRoute] string id) =>
        Run(logger, async () =>
        {
            if (!Guid.TryParse(id, out var sid))
            {
                return Err(400, "Invalid sticky id");
            }
            await viewsPagesService.DeleteStickyAsync(slug, sid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete sticky");
}
