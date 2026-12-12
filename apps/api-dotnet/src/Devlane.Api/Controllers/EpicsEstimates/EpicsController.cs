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
public sealed class EpicsController(
    EpicService epicService
) : EpicsEstimatesControllerBase
{
    /// <summary>API: liệt kê epic của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics/")]
    public Task<IResult> ListEpics([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, "Failed to list epics", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            return Results.Ok((await epicService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(e => e.ToJson()).ToList());
        });

    /// <summary>API: lấy tiến độ của các epic.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics-progress/")]
    public Task<IResult> GetEpicsProgress([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, "Failed to load epic progress", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            return Results.Ok(await epicService.ProgressAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted));
        });

    /// <summary>API: tạo epic mới.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/epics/")]
    public Task<IResult> CreateEpic([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, "Failed to create epic", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var body = await RequireBodyAsync(HttpContext);
            var name = RequiredName(body);
            var desc = body.Str("description") ?? "";
            var prio = body.Str("priority") ?? "";
            var state = GuidOf(body, "state_id");
            var asg = GuidList(body, "assignee_ids") ?? [];
            var lab = GuidList(body, "label_ids") ?? [];
            var e = await epicService.CreateAsync(slug, pid, HttpContext.Me().Id, name, desc, prio, state, asg, lab, HttpContext.RequestAborted);
            return Results.Json(e.ToJson(), statusCode: 201);
        });

    /// <summary>API: lấy một epic.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/")]
    public Task<IResult> GetEpic(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string epicId
    ) =>
        Run(HttpContext, "Failed to get epic", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(epicId, out var eid))
            {
                return Err(400, "Invalid epic ID");
            }
            return Results.Ok((await epicService.GetAsync(slug, pid, eid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
        });

    /// <summary>API: cập nhật epic.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/")]
    public Task<IResult> UpdateEpic(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string epicId
    ) =>
        Run(HttpContext, "Failed to update epic", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(epicId, out var eid))
            {
                return Err(400, "Invalid epic ID");
            }
            var uid = HttpContext.Me().Id;
            await epicService.GetAsync(slug, pid, eid, uid, HttpContext.RequestAborted); // 404 before the body is read, like Go
            var body = await Body.ReadAsync(HttpContext); // Go ignored bind errors here
            string? name = null, prio = null, desc = null;
            Guid? state = null;
            List<Guid>? asg = null, lab = null;
            if (body is not null)
            {
                name = body.TryStr("name");
                if (name == "")
                {
                    name = null;
                }
                prio = body.TryStr("priority");
                if (prio == "")
                {
                    prio = null;
                }
                desc = body.TryStr("description");
                try
                {
                    state = GuidOf(body, "state_id");
                    asg = GuidList(body, "assignee_ids");
                    lab = GuidList(body, "label_ids");
                }
                catch (BadBody) { /* ignored */ }
            }
            return Results.Ok((await epicService.UpdateAsync(slug, pid, eid, uid, name, prio, desc, state, asg, lab, HttpContext.RequestAborted)).ToJson());
        });

    /// <summary>API: xoá epic.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/")]
    public Task<IResult> DeleteEpic(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string epicId
    ) =>
        Run(HttpContext, "Failed to delete epic", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(epicId, out var eid))
            {
                return Err(400, "Invalid epic ID");
            }
            await epicService.DeleteAsync(slug, pid, eid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        });

    /// <summary>API: liệt kê issue con của epic.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/issues/")]
    public Task<IResult> ListEpicIssues(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string epicId
    ) =>
        Run(HttpContext, "Failed to list epic issues", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(epicId, out var eid))
            {
                return Err(400, "Invalid epic ID");
            }
            return Results.Ok((await epicService.ListChildrenAsync(slug, pid, eid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(e => e.ToJson()).ToList());
        });

    /// <summary>API: thêm issue vào epic.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/issues/")]
    public Task<IResult> AddIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string epicId
    ) =>
        Run(HttpContext, "Failed to add issue to epic", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(epicId, out var eid))
            {
                return Err(400, "Invalid epic ID");
            }
            var body = await RequireBodyAsync(HttpContext);
            var iid = GuidOf(body, "issue_id") ?? throw new BadBody("Invalid request", "Key: 'IssueID' Error:Field validation for 'IssueID' failed on the 'required' tag");
            await epicService.AddIssueAsync(slug, pid, eid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        });

    /// <summary>API: gỡ issue khỏi epic.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/issues/{issueId}/")]
    public Task<IResult> RemoveIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string epicId,
        [FromRoute] string issueId
    ) =>
        Run(HttpContext, "Failed to remove issue from epic", async () =>
            {
                if (!Parse(projectId, out var pid))
                {
                    return Err(400, "Invalid project ID");
                }
                if (!Parse(epicId, out var eid))
                {
                    return Err(400, "Invalid epic ID");
                }
                if (!Parse(issueId, out var iid))
                {
                    return Err(400, "Invalid issue ID");
                }
                await epicService.RemoveIssueAsync(slug, pid, eid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
                return Results.NoContent();
            });
}
