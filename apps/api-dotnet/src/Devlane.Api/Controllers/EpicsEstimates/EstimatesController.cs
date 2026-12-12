using System.Globalization;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.EpicsEstimates;
using Devlane.Api.Errors;
using Devlane.Application.EpicsEstimates;
using Devlane.Application.Projects;
using Devlane.Application.Users;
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
    [EpicEstimateErrors("Failed to list estimates")]
    public async Task<IResult> ListEstimates([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        return Results.Ok((await estimateService.ListAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(e => e.ToResponse()).ToList());
    }

    /// <summary>API: tạo bộ ước lượng.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/estimates/")]
    [EpicEstimateErrors("Failed to create estimate")]
    public async Task<IResult> CreateEstimate([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateEstimateRequest? body)
    {
        var b = JsonBodyGuard.Require(body);
        var name = RequiredName(b.Name);
        var e = await estimateService.CreateAsync(slug, projectId, HttpContext.Me().Id, name, b.Description ?? "", b.Type ?? "", b.LastUsed ?? false, Points(b.Points) ?? [], HttpContext.RequestAborted);
        return Results.Json(e.ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một bộ ước lượng.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/estimates/{pk}/")]
    [EpicEstimateErrors("Failed to load estimate")]
    public async Task<IResult> GetEstimate(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid estimate ID")] Guid pk
    )
    {
        return Results.Ok((await estimateService.GetAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: cập nhật bộ ước lượng.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/estimates/{pk}/")]
    [EpicEstimateErrors("Failed to update estimate")]
    public async Task<IResult> UpdateEstimate(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid estimate ID")] Guid pk,
        [JsonBody] UpdateEstimateRequest? body
    )
    {
        var b = JsonBodyGuard.Require(body);
        var e = await estimateService.UpdateAsync(slug, projectId, pk, HttpContext.Me().Id, b.Name, b.Description, b.Type, b.LastUsed, Points(b.Points), HttpContext.RequestAborted);
        return Results.Ok(e.ToResponse());
    }

    /// <summary>API: xoá bộ ước lượng.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/estimates/{pk}/")]
    [EpicEstimateErrors("Failed to delete estimate")]
    public async Task<IResult> DeleteEstimate(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid estimate ID")] Guid pk
    )
    {
        await estimateService.DeleteAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
