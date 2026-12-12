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
public sealed class IntakeController(
    IntakeService intakeService
) : EpicsEstimatesControllerBase
{
    /// <summary>API: liệt kê mục intake.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/intake-issues/")]
    public Task<IResult> ListIntakeIssues([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, "Intake request failed", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            return Results.Ok(await intakeService.ListAsync(slug, pid, HttpContext.Me().Id, StatusFilter(Request.Query["status"].ToString()), HttpContext.RequestAborted));
        });

    /// <summary>API: đếm số mục intake đang chờ.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/intake-issues/count/")]
    public Task<IResult> GetCount([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, "Intake request failed", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            return Results.Ok(new { pending = await intakeService.PendingCountAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted) });
        });

    /// <summary>API: chấp nhận, từ chối, tạm hoãn hoặc đánh dấu trùng một mục intake.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/intake-issues/{pk}/")]
    public Task<IResult> UpdateIntakeIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, "Intake request failed", async () =>
        {
            if (!Parse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Parse(pk, out var itemId))
            {
                return Err(400, "Invalid intake item ID");
            }
            var body = await RequireBodyAsync(HttpContext);
            var action = body.Str("action");
            if (string.IsNullOrEmpty(action))
            {
                throw new BadBody("Invalid request", "Key: 'Action' Error:Field validation for 'Action' failed on the 'required' tag");
            }
            DateTime? till = null;
            var tillStr = body.Str("snoozed_till");
            if (tillStr is not null)
            {
                if (!DateTimeOffset.TryParse(tillStr, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t))
                {
                    throw new BadBody("Invalid request", "parsing time as RFC 3339 failed");
                }
                till = t.UtcDateTime;
            }
            var dupStr = body.Str("duplicate_to_id");
            var uid = HttpContext.Me().Id;
            var ct = HttpContext.RequestAborted;
            switch (action)
            {
                case "accept":
                    await intakeService.AcceptAsync(slug, pid, itemId, uid, ct);
                    break;
                case "decline":
                    await intakeService.DeclineAsync(slug, pid, itemId, uid, ct);
                    break;
                case "snooze":
                    if (till is null)
                    {
                        return Err(400, IntakeService.NeedSnooze);
                    }
                    await intakeService.SnoozeAsync(slug, pid, itemId, uid, till.Value, ct);
                    break;
                case "duplicate":
                    if (dupStr is null)
                    {
                        return Err(400, IntakeService.NeedDup);
                    }
                    if (!Parse(dupStr, out var dup))
                    {
                        return Err(400, "Invalid duplicate_to_id");
                    }
                    await intakeService.DuplicateAsync(slug, pid, itemId, uid, dup, ct);
                    break;
                default:
                    return Err(400, "Unknown action");
            }
            return Results.NoContent();
        });
}
