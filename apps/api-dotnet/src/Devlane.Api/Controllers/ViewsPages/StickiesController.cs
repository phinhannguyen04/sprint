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
public sealed class StickiesController(
    ViewsPagesService viewsPagesService
) : ViewsPagesControllerBase
{
    /// <summary>API: liệt kê sticky.</summary>
    [HttpGet("api/workspaces/{slug}/stickies/")]
    [ViewPageErrors("Failed to list stickies")]
    public async Task<IResult> ListStickies([FromRoute] string slug) =>
        List(await viewsPagesService.ListStickiesAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToResponse());

    /// <summary>API: tạo sticky.</summary>
    [HttpPost("api/workspaces/{slug}/stickies/")]
    [ViewPageErrors("Failed to create sticky")]
    public async Task<IResult> CreateSticky([FromRoute] string slug, [JsonBody] StickyRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        var x = await viewsPagesService.CreateStickyAsync(slug, HttpContext.Me().Id, b.Name ?? "", b.Description ?? "", b.Color ?? "", HttpContext.RequestAborted);
        return Results.Json(x.ToResponse(), statusCode: 201);
    }

    /// <summary>API: cập nhật sticky.</summary>
    [HttpPatch("api/workspaces/{slug}/stickies/{id}/")]
    [ViewPageErrors("Failed to update sticky")]
    public async Task<IResult> UpdateSticky([FromRoute] string slug, [RouteGuid("Invalid sticky id")] Guid id, [JsonBody] StickyRequest? b)
    {
        if (b is null)
        {
            return BadJson();
        }
        var x = await viewsPagesService.UpdateStickyAsync(slug, id, HttpContext.Me().Id, b.Name ?? "", b.Description ?? "", b.Color ?? "", HttpContext.RequestAborted);
        return Results.Ok(x.ToResponse());
    }

    /// <summary>API: xoá sticky.</summary>
    [HttpDelete("api/workspaces/{slug}/stickies/{id}/")]
    [ViewPageErrors("Failed to delete sticky")]
    public async Task<IResult> DeleteSticky([FromRoute] string slug, [RouteGuid("Invalid sticky id")] Guid id)
    {
        await viewsPagesService.DeleteStickyAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
