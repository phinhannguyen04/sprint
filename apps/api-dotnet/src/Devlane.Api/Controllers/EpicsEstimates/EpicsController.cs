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
public sealed class EpicsController(
    EpicService epicService
) : EpicsEstimatesControllerBase
{
    /// <summary>API: liệt kê epic của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics/")]
    [EpicEstimateErrors("Failed to list epics")]
    public async Task<IResult> ListEpics([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        return Results.Ok((await epicService.ListAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(e => e.ToResponse()).ToList());
    }

    /// <summary>API: lấy tiến độ của các epic.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics-progress/")]
    [EpicEstimateErrors("Failed to load epic progress")]
    public async Task<IResult> GetEpicsProgress([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        return Results.Ok(await epicService.ProgressAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted));
    }

    /// <summary>API: tạo epic mới.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/epics/")]
    [EpicEstimateErrors("Failed to create epic")]
    public async Task<IResult> CreateEpic([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateEpicRequest? body)
    {
        var b = JsonBodyGuard.Require(body);
        var name = RequiredName(b.Name);
        var e = await epicService.CreateAsync(slug, projectId, HttpContext.Me().Id, name, b.Description ?? "", b.Priority ?? "", b.StateId, b.AssigneeIds ?? [], b.LabelIds ?? [], HttpContext.RequestAborted);
        return Results.Json(e.ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một epic.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/")]
    [EpicEstimateErrors("Failed to get epic")]
    public async Task<IResult> GetEpic(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid epic ID")] Guid epicId
    )
    {
        return Results.Ok((await epicService.GetAsync(slug, projectId, epicId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: cập nhật epic.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/")]
    [EpicEstimateErrors("Failed to update epic")]
    public async Task<IResult> UpdateEpic(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid epic ID")] Guid epicId,
        [JsonBody] UpdateEpicRequest? body
    )
    {
        var uid = HttpContext.Me().Id;
        await epicService.GetAsync(slug, projectId, epicId, uid, HttpContext.RequestAborted); // a missing epic is a 404 whatever the body holds
        var name = string.IsNullOrEmpty(body?.Name) ? null : body.Name;
        var priority = string.IsNullOrEmpty(body?.Priority) ? null : body.Priority;
        return Results.Ok((await epicService.UpdateAsync(slug, projectId, epicId, uid, name, priority, body?.Description, body?.StateId, body?.AssigneeIds, body?.LabelIds, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá epic.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/")]
    [EpicEstimateErrors("Failed to delete epic")]
    public async Task<IResult> DeleteEpic(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid epic ID")] Guid epicId
    )
    {
        await epicService.DeleteAsync(slug, projectId, epicId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê issue con của epic.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/issues/")]
    [EpicEstimateErrors("Failed to list epic issues")]
    public async Task<IResult> ListEpicIssues(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid epic ID")] Guid epicId
    )
    {
        return Results.Ok((await epicService.ListChildrenAsync(slug, projectId, epicId, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(e => e.ToResponse()).ToList());
    }

    /// <summary>API: thêm issue vào epic.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/issues/")]
    [EpicEstimateErrors("Failed to add issue to epic")]
    public async Task<IResult> AddIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid epic ID")] Guid epicId,
        [JsonBody] EpicIssueRequest? body
    )
    {
        var iid = JsonBodyGuard.Require(body).IssueId ?? throw new BadBody("Invalid request", "issue_id is required");
        await epicService.AddIssueAsync(slug, projectId, epicId, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: gỡ issue khỏi epic.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/epics/{epicId}/issues/{issueId}/")]
    [EpicEstimateErrors("Failed to remove issue from epic")]
    public async Task<IResult> RemoveIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid epic ID")] Guid epicId,
        [RouteGuid("Invalid issue ID")] Guid issueId
    )
    {
        await epicService.RemoveIssueAsync(slug, projectId, epicId, issueId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
