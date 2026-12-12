using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.EpicsEstimates;
using Devlane.Application.Projects;
using Devlane.Domain.EpicsEstimates;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.EpicsEstimates;

[ApiController]
[Authorize]
public sealed class EstimatesController(
    EstimateService estimateService
) : EpicsEstimatesControllerBase
{
    /// <summary>API: liệt kê bộ ước lượng.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/estimates/")]
    public Task<IResult> ListEstimates([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, "Failed to list estimates", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            return Results.Ok((await estimateService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(e => e.ToJson()).ToList());
        });

    /// <summary>API: tạo bộ ước lượng.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/estimates/")]
    public Task<IResult> CreateEstimate([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, "Failed to create estimate", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var body = await RequireBodyAsync(HttpContext);
            var name = RequiredName(body);
            var e = await estimateService.CreateAsync(slug, pid, HttpContext.Me().Id, name, body.Str("description") ?? "", body.Str("type") ?? "", body.Bool("last_used") ?? false,
                Points(body) ?? [], HttpContext.RequestAborted);
            return Results.Json(e.ToJson(), statusCode: 201);
        });

    /// <summary>API: lấy một bộ ước lượng.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/estimates/{pk}/")]
    public Task<IResult> GetEstimate(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, "Failed to load estimate", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(pk, out var id))
            {
                return Err(400, "Invalid estimate ID");
            }
            return Results.Ok((await estimateService.GetAsync(slug, pid, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
        });

    /// <summary>API: cập nhật bộ ước lượng.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/estimates/{pk}/")]
    public Task<IResult> UpdateEstimate(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, "Failed to update estimate", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(pk, out var id))
            {
                return Err(400, "Invalid estimate ID");
            }
            var body = await RequireBodyAsync(HttpContext);
            var e = await estimateService.UpdateAsync(slug, pid, id, HttpContext.Me().Id, body.Str("name"), body.Str("description"), body.Str("type"), body.Bool("last_used"), Points(body), HttpContext.RequestAborted);
            return Results.Ok(e.ToJson());
        });

    /// <summary>API: xoá bộ ước lượng.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/estimates/{pk}/")]
    public Task<IResult> DeleteEstimate(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, "Failed to delete estimate", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(pk, out var id))
            {
                return Err(400, "Invalid estimate ID");
            }
            await estimateService.DeleteAsync(slug, pid, id, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        });
}
