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
public sealed class PlanningPokerController : EpicsEstimatesControllerBase
{
    /// <summary>API: lấy trạng thái planning poker.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/")]
    [EpicEstimateErrors(PokerFailed)]
    public async Task<IResult> GetPoker(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk
    )
    {
        var poker = HttpContext.RequestServices.GetRequiredService<PokerService>();
        return Results.Ok(await poker.StateAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted));
    }

    /// <summary>API: bắt đầu vòng poker.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/start/")]
    [EpicEstimateErrors(PokerFailed)]
    public async Task<IResult> Start(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk
    )
    {
        var poker = HttpContext.RequestServices.GetRequiredService<PokerService>();
        return Results.Ok(await poker.StartAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted));
    }

    /// <summary>API: lật bài.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/reveal/")]
    [EpicEstimateErrors(PokerFailed)]
    public async Task<IResult> Reveal(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk
    )
    {
        var poker = HttpContext.RequestServices.GetRequiredService<PokerService>();
        return Results.Ok(await poker.RevealAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted));
    }

    /// <summary>API: bắt đầu lại vòng poker.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/restart/")]
    [EpicEstimateErrors(PokerFailed)]
    public async Task<IResult> Restart(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk
    )
    {
        var poker = HttpContext.RequestServices.GetRequiredService<PokerService>();
        return Results.Ok(await poker.RestartAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted));
    }

    /// <summary>API: rút lại phiếu bầu.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/vote/")]
    [EpicEstimateErrors(PokerFailed)]
    public async Task<IResult> RetractVote(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk
    )
    {
        var poker = HttpContext.RequestServices.GetRequiredService<PokerService>();
        return Results.Ok(await poker.RetractAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted));
    }

    /// <summary>API: bỏ phiếu.</summary>
    [HttpPut("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/vote/")]
    [EpicEstimateErrors(PokerFailed)]
    public async Task<IResult> Vote(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk,
        [JsonBody] PokerValueRequest? body
    )
    {
        var v = RequiredValue(body?.Value);
        return Results.Ok(await HttpContext.RequestServices.GetRequiredService<PokerService>().VoteAsync(slug, projectId, pk, HttpContext.Me().Id, v, HttpContext.RequestAborted));
    }

    /// <summary>API: chốt giá trị ước lượng.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/finalize/")]
    [EpicEstimateErrors(PokerFailed)]
    public async Task<IResult> Finalize(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk,
        [JsonBody] PokerValueRequest? body
    )
    {
        var v = RequiredValue(body?.Value);
        return Results.Ok(await HttpContext.RequestServices.GetRequiredService<PokerService>().FinalizeAsync(slug, projectId, pk, HttpContext.Me().Id, v, HttpContext.RequestAborted));
    }
}
