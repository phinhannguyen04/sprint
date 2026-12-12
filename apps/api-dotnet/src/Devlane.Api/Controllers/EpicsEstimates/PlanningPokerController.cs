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
public sealed class PlanningPokerController : EpicsEstimatesControllerBase
{
    /// <summary>API: lấy trạng thái planning poker.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/")]
    public Task<IResult> GetPoker(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Go(HttpContext, slug, projectId, pk, (s, p, i, u) => s.StateAsync(slug, p, i, u, HttpContext.RequestAborted));

    /// <summary>API: bắt đầu vòng poker.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/start/")]
    public Task<IResult> Start(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Go(HttpContext, slug, projectId, pk, (s, p, i, u) => s.StartAsync(slug, p, i, u, HttpContext.RequestAborted));

    /// <summary>API: lật bài.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/reveal/")]
    public Task<IResult> Reveal(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Go(HttpContext, slug, projectId, pk, (s, p, i, u) => s.RevealAsync(slug, p, i, u, HttpContext.RequestAborted));

    /// <summary>API: bắt đầu lại vòng poker.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/restart/")]
    public Task<IResult> Restart(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Go(HttpContext, slug, projectId, pk, (s, p, i, u) => s.RestartAsync(slug, p, i, u, HttpContext.RequestAborted));

    /// <summary>API: rút lại phiếu bầu.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/vote/")]
    public Task<IResult> RetractVote(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Go(HttpContext, slug, projectId, pk, (s, p, i, u) => s.RetractAsync(slug, p, i, u, HttpContext.RequestAborted));

    /// <summary>API: bỏ phiếu.</summary>
    [HttpPut("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/vote/")]
    public Task<IResult> Vote(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, PokerFailed, async () =>
        {
            if (!Parse(projectId, out var p))
            {
                return Err(400, "Invalid project id");
            }
            if (!Parse(pk, out var i))
            {
                return Err(400, "Invalid issue id");
            }
            var v = await ValueAsync(HttpContext);
            return Results.Ok(await HttpContext.RequestServices.GetRequiredService<PokerService>().VoteAsync(slug, p, i, HttpContext.Me().Id, v, HttpContext.RequestAborted));
        });

    /// <summary>API: chốt giá trị ước lượng.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/finalize/")]
    public Task<IResult> Finalize(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(HttpContext, PokerFailed, async () =>
        {
            if (!Parse(projectId, out var p))
            {
                return Err(400, "Invalid project id");
            }
            if (!Parse(pk, out var i))
            {
                return Err(400, "Invalid issue id");
            }
            var v = await ValueAsync(HttpContext);
            return Results.Ok(await HttpContext.RequestServices.GetRequiredService<PokerService>().FinalizeAsync(slug, p, i, HttpContext.Me().Id, v, HttpContext.RequestAborted));
        });
}
