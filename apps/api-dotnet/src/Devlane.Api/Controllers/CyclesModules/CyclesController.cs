using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.CyclesModules;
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
    public Task<IResult> ListCycles([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : Results.Ok((await cycleService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToJson()).ToList()), "Failed to list cycles");

    /// <summary>API: lấy tiến độ của tất cả cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles-progress/")]
    public Task<IResult> GetAllProgress([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : Json(await cycleService.ProgressBulkAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)), "Failed to load cycle progress");

    /// <summary>API: tạo cycle mới.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/cycles/")]
    public Task<IResult> CreateCycle([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e))
            {
                return e!;
            }
            var b = await Required(HttpContext);
            var name = ReqName(b);
            var desc = b.Str("description");
            var sd = ParseTime(b.Str("start_date"));
            var ed = ParseTime(b.Str("end_date"));
            HttpContext.Items["cm.datemsg"] = "cycle start date must be on or before the end date";
            return Results.Json((await cycleService.CreateAsync(slug, pid, HttpContext.Me().Id, name, desc, sd, ed, HttpContext.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create cycle");

    /// <summary>API: lấy một cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/")]
    public Task<IResult> GetCycle(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId
    ) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(cycleId, "cycle ID", out var cid, out e) ? e!
        : Results.Ok((await cycleService.GetAsync(slug, pid, cid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Failed to get cycle");

    /// <summary>API: cập nhật cycle.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/")]
    public Task<IResult> UpdateCycle(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e))
            {
                return e!;
            }
            if (!Id(cycleId, "cycle ID", out var cid, out e))
            {
                return e!;
            }
            var b = await Optional(HttpContext);
            var name = b.Str("name");
            var desc = b.Str("description");
            b.Str("status");
            var sd = UpdatableDate(b, "start_date", false);
            var ed = UpdatableDate(b, "end_date", false);
            HttpContext.Items["cm.datemsg"] = "cycle start date must be on or before the end date";
            return Results.Ok((await cycleService.UpdateAsync(slug, pid, cid, HttpContext.Me().Id, name, desc, sd, ed, HttpContext.RequestAborted)).ToJson());
        }, "Failed to update cycle");

    /// <summary>API: xoá cycle.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/")]
    public Task<IResult> DeleteCycle(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e))
            {
                return e!;
            }
            if (!Id(cycleId, "cycle ID", out var cid, out e))
            {
                return e!;
            }
            await cycleService.DeleteAsync(slug, pid, cid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete cycle");

    /// <summary>API: liệt kê issue trong cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/issues/")]
    public Task<IResult> ListCycleIssues(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId
    ) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(cycleId, "cycle ID", out var cid, out e) ? e!
        : Results.Ok(await cycleService.ListIssueIdsAsync(slug, pid, cid, HttpContext.Me().Id, HttpContext.RequestAborted)), "Failed to list cycle issues");

    /// <summary>API: thêm issue vào cycle.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/issues/")]
    public Task<IResult> AddIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e))
            {
                return e!;
            }
            if (!Id(cycleId, "cycle ID", out var cid, out e))
            {
                return e!;
            }
            var iid = IssueIdBody(await Required(HttpContext));
            await cycleService.AddIssueAsync(slug, pid, cid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to link cycle issue");

    /// <summary>API: gỡ issue khỏi cycle.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/issues/{issueId}/")]
    public Task<IResult> RemoveIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId,
        [FromRoute] string issueId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e))
            {
                return e!;
            }
            if (!Id(cycleId, "cycle ID", out var cid, out e))
            {
                return e!;
            }
            if (!Id(issueId, "issue ID", out var iid, out e))
            {
                return e!;
            }
            await cycleService.RemoveIssueAsync(slug, pid, cid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to unlink cycle issue");

    /// <summary>API: kết thúc cycle và chuyển các issue chưa xong.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/transfer-issues/")]
    public Task<IResult> TransferIssues(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e))
            {
                return e!;
            }
            if (!Id(cycleId, "cycle ID", out var cid, out e))
            {
                return e!;
            }
            var b = await Optional(HttpContext);
            Guid? target = null;
            var t = b.Str("target_cycle_id");
            if (!string.IsNullOrEmpty(t))
            {
                target = Guid.TryParse(t, out var tg) ? tg : throw new BadBody("Invalid target_cycle_id");
            }
            var (cy, moved) = await cycleService.CompleteAsync(slug, pid, cid, target, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.Ok(new Dictionary<string, object?> { ["cycle"] = cy.ToJson(), ["transferred_count"] = moved });
        }, "Failed to complete cycle");

    /// <summary>API: lấy tiến độ của một cycle.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/progress/")]
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/cycle-progress/")]
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/cycles/{cycleId}/analytics")]
    public Task<IResult> GetProgress(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string cycleId
    ) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(cycleId, "cycle ID", out var cid, out e) ? e!
        : Results.Ok(await cycleService.ProgressAsync(slug, pid, cid, HttpContext.Me().Id, HttpContext.RequestAborted)), "Failed to get cycle progress");
}
