using System.Globalization;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.EpicsEstimates;
using Devlane.Api.Errors;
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
public sealed class IntakeController(
    IntakeService intakeService
) : EpicsEstimatesControllerBase
{
    /// <summary>API: liệt kê mục intake.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/intake-issues/")]
    [EpicEstimateErrors("Intake request failed")]
    public async Task<IResult> ListIntakeIssues([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        return Results.Ok(await intakeService.ListAsync(slug, projectId, HttpContext.Me().Id, StatusFilter(Request.Query["status"].ToString()), HttpContext.RequestAborted));
    }

    /// <summary>API: đếm số mục intake đang chờ.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/intake-issues/count/")]
    [EpicEstimateErrors("Intake request failed")]
    public async Task<IResult> GetCount([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        return Results.Ok(new { pending = await intakeService.PendingCountAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted) });
    }

    /// <summary>API: chấp nhận, từ chối, tạm hoãn hoặc đánh dấu trùng một mục intake.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/intake-issues/{pk}/")]
    [EpicEstimateErrors("Intake request failed")]
    public async Task<IResult> UpdateIntakeIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid intake item ID")] Guid pk,
        [JsonBody] IntakeActionRequest? body
    )
    {
        var b = JsonBodyGuard.Require(body);
        var action = b.Action;
        if (string.IsNullOrEmpty(action))
        {
            throw new BadBody("Invalid request", "action is required");
        }
        DateTime? till = null;
        if (b.SnoozedTill is not null)
        {
            if (!DateTimeOffset.TryParse(b.SnoozedTill, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t))
            {
                throw new BadBody("Invalid request", "snoozed_till must be an RFC 3339 timestamp");
            }
            till = t.UtcDateTime;
        }
        var dupStr = b.DuplicateToId;
        var uid = HttpContext.Me().Id;
        var ct = HttpContext.RequestAborted;
        switch (action)
        {
            case "accept":
                await intakeService.AcceptAsync(slug, projectId, pk, uid, ct);
                break;
            case "decline":
                await intakeService.DeclineAsync(slug, projectId, pk, uid, ct);
                break;
            case "snooze":
                if (till is null)
                {
                    return Err(400, IntakeService.NeedSnooze);
                }
                await intakeService.SnoozeAsync(slug, projectId, pk, uid, till.Value, ct);
                break;
            case "duplicate":
                if (dupStr is null)
                {
                    return Err(400, IntakeService.NeedDup);
                }
                if (!Guid.TryParse(dupStr, out var dup))
                {
                    return Err(400, "Invalid duplicate_to_id");
                }
                await intakeService.DuplicateAsync(slug, projectId, pk, uid, dup, ct);
                break;
            default:
                return Err(400, "Unknown action");
        }
        return Results.NoContent();
    }
}
