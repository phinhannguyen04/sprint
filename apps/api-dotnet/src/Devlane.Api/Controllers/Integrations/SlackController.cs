using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Devlane.Application.Integrations.GitHub;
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
    public Task<IResult> ListChannels([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        Results.Ok((await integrationService.SlackListChannelsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => new { id = x.Id, name = x.Name }).ToList()));

    /// <summary>API: lấy kênh Slack đã liên kết với project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    public Task<IResult> GetChannel([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project ID"));
        }
        return Run(HttpContext, async () =>
        {
            var l = await integrationService.SlackGetChannelAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return l is null ? Results.Text("null", "application/json") : Results.Ok(l.ToJson());
        });
    }

    /// <summary>API: liên kết kênh Slack với project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    public async Task<IResult> LinkChannel([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        var b = await ReadObject(HttpContext);
        if (b is null)
        {
            return Err(400, "Invalid request payload");
        }
        string? Str(string k) => b[k] is JsonValue v && v.TryGetValue<string>(out var x) ? x : null;
        return await Run(HttpContext, async () => Results.Json((await integrationService.SlackLinkChannelAsync(slug, pid, HttpContext.Me().Id, Str("channel_id") ?? "", Str("channel_name") ?? "", HttpContext.RequestAborted)).ToJson(), statusCode: 201));
    }

    /// <summary>API: cập nhật sự kiện gửi tới kênh Slack.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    public async Task<IResult> UpdateChannel(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        var b = await ReadObject(HttpContext);
        if (b is null)
        {
            return Err(400, "Invalid request payload");
        }
        if (b["events"] is not null and not JsonObject)
        {
            return Err(400, "Invalid request payload");
        }
        return await Run(HttpContext, async () => Results.Ok((await integrationService.SlackUpdateChannelAsync(slug, pid, HttpContext.Me().Id, b["events"] as JsonObject, HttpContext.RequestAborted)).ToJson()));
    }

    /// <summary>API: gỡ liên kết kênh Slack.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/integrations/slack/channel/")]
    public Task<IResult> UnlinkChannel([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project ID"));
        }
        return Run(HttpContext, async () =>
{
    await integrationService.SlackUnlinkChannelAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
    return Results.NoContent();
});
    }
}
