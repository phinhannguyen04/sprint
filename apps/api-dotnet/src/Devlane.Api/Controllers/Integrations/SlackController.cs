using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Integrations;
using Devlane.Api.Errors;
using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Devlane.Application.Integrations.GitHub;
using Devlane.Application.Users;
using Devlane.Application.Webhooks;
using Devlane.Domain.Integrations;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Integrations;

[ApiController]
[Authorize]
public sealed class SlackController(
    IntegrationService integrationService
) : IntegrationsControllerBase
{
    /// <summary>API: liệt kê kênh Slack.</summary>
    [HttpGet("api/workspaces/{slug}/integrations/slack/channels/")]
    [IntegrationErrors]
    public async Task<IResult> ListChannels([FromRoute] string slug) =>
        Results.Ok((await integrationService.SlackListChannelsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => new { id = x.Id, name = x.Name }).ToList());

    /// <summary>API: lấy kênh Slack đã liên kết với project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    [IntegrationErrors]
    public async Task<IResult> GetChannel([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        var l = await integrationService.SlackGetChannelAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return l is null ? Results.Text("null", "application/json") : Results.Ok(l.ToResponse());
    }

    /// <summary>API: liên kết kênh Slack với project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    [IntegrationErrors]
    public async Task<IResult> LinkChannel([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody(IgnoreCase = true)] LinkSlackChannelRequest? body)
    {
        if (body is null)
        {
            return Err(400, "Invalid request payload");
        }
        return Results.Json((await integrationService.SlackLinkChannelAsync(slug, projectId, HttpContext.Me().Id, body.ChannelId ?? "", body.ChannelName ?? "", HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: cập nhật sự kiện gửi tới kênh Slack.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    [IntegrationErrors]
    public async Task<IResult> UpdateChannel(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [JsonBody(IgnoreCase = true)] UpdateSlackChannelRequest? body
    )
    {
        if (body is null)
        {
            return Err(400, "Invalid request payload");
        }
        return Results.Ok((await integrationService.SlackUpdateChannelAsync(slug, projectId, HttpContext.Me().Id, body.Events, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: gỡ liên kết kênh Slack.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    [IntegrationErrors]
    public async Task<IResult> UnlinkChannel([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        await integrationService.SlackUnlinkChannelAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
