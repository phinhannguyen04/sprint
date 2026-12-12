using System.Globalization;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.CyclesModules;
using Devlane.Api.Errors;
using Devlane.Application.CyclesModules;
using Devlane.Application.Users;
using Devlane.Domain.CyclesModules;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.CyclesModules;

[ApiController]
[Authorize]
public sealed class CyclesController(
    CycleService cycleService
) : CyclesModulesControllerBase
{
    /// <summary>API: liệt kê cycle của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/")]
    [CycleModuleErrors("Failed to list cycles")]
    public async Task<IResult> ListCycles([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        Results.Ok((await cycleService.ListAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToResponse()).ToList());

    /// <summary>API: lấy tiến độ của tất cả cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles-progress/")]
    [CycleModuleErrors("Failed to load cycle progress")]
    public async Task<IResult> GetAllProgress([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        Json(await cycleService.ProgressBulkAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: tạo cycle mới.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/cycles/")]
    [CycleModuleErrors("Failed to create cycle", InvalidDates = "cycle start date must be on or before the end date")]
    public async Task<IResult> CreateCycle([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateCycleRequest? body)
    {
        var b = JsonBodyGuard.Require(body);
        var name = ReqName(b.Name);
        var sd = ParseTime(b.StartDate);
        var ed = ParseTime(b.EndDate);
        return Results.Json((await cycleService.CreateAsync(slug, projectId, HttpContext.Me().Id, name, b.Description, sd, ed, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/")]
    [CycleModuleErrors("Failed to get cycle")]
    public async Task<IResult> GetCycle(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId
    ) =>
        Results.Ok((await cycleService.GetAsync(slug, projectId, cycleId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: cập nhật cycle.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/")]
    [CycleModuleErrors("Failed to update cycle", InvalidDates = "cycle start date must be on or before the end date")]
    public async Task<IResult> UpdateCycle(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId,
        [JsonBody(AllowEmpty = true)] UpdateCycleRequest? body
    )
    {
        var b = JsonBodyGuard.Require(body);
        var sd = UpdatableDate(b.StartDate, "start_date", false);
        var ed = UpdatableDate(b.EndDate, "end_date", false);
        return Results.Ok((await cycleService.UpdateAsync(slug, projectId, cycleId, HttpContext.Me().Id, b.Name, b.Description, sd, ed, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá cycle.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/")]
    [CycleModuleErrors("Failed to delete cycle")]
    public async Task<IResult> DeleteCycle(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId
    )
    {
        await cycleService.DeleteAsync(slug, projectId, cycleId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê issue trong cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/issues/")]
    [CycleModuleErrors("Failed to list cycle issues")]
    public async Task<IResult> ListCycleIssues(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId
    ) =>
        Results.Ok(await cycleService.ListIssueIdsAsync(slug, projectId, cycleId, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: thêm issue vào cycle.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/issues/")]
    [CycleModuleErrors("Failed to link cycle issue")]
    public async Task<IResult> AddIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId,
        [JsonBody] CycleModuleIssueRequest? body
    )
    {
        var iid = IssueIdBody(JsonBodyGuard.Require(body).IssueId);
        await cycleService.AddIssueAsync(slug, projectId, cycleId, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: gỡ issue khỏi cycle.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/issues/{issueId}/")]
    [CycleModuleErrors("Failed to unlink cycle issue")]
    public async Task<IResult> RemoveIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId,
        [RouteGuid("Invalid issue ID")] Guid issueId
    )
    {
        await cycleService.RemoveIssueAsync(slug, projectId, cycleId, issueId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: kết thúc cycle và chuyển các issue chưa xong.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/transfer-issues/")]
    [CycleModuleErrors("Failed to complete cycle")]
    public async Task<IResult> TransferIssues(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId,
        [JsonBody(AllowEmpty = true)] TransferIssuesRequest? body
    )
    {
        var t = JsonBodyGuard.Require(body).TargetCycleId;
        Guid? target = null;
        if (!string.IsNullOrEmpty(t))
        {
            target = Guid.TryParse(t, out var tg) ? tg : throw new BadBody("Invalid target_cycle_id");
        }
        var (cy, moved) = await cycleService.CompleteAsync(slug, projectId, cycleId, target, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.Ok(new Dictionary<string, object?> { ["cycle"] = cy.ToResponse(), ["transferred_count"] = moved });
    }

    /// <summary>API: lấy tiến độ của một cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/progress/")]
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/cycle-progress/")]
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/analytics")]
    [CycleModuleErrors("Failed to get cycle progress")]
    public async Task<IResult> GetProgress(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid cycle ID")] Guid cycleId
    ) =>
        Results.Ok(await cycleService.ProgressAsync(slug, projectId, cycleId, HttpContext.Me().Id, HttpContext.RequestAborted));
}
