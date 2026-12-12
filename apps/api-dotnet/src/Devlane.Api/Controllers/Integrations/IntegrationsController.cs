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
public sealed class IntegrationsController(
    IntegrationService integrationService
) : IntegrationsControllerBase
{
    /// <summary>API: liệt kê các tích hợp được hỗ trợ.</summary>
    [HttpGet("api/integrations/")]
    public Task<IResult> ListAvailable() =>
        Run(HttpContext, async () =>
        Results.Ok((await integrationService.ListAvailableAsync(HttpContext.RequestAborted)).Select(i => i.ToJson()).ToList()));

    /// <summary>API: liệt kê các tích hợp đã cài.</summary>
    [HttpGet("api/workspaces/{slug}/integrations/")]
    public Task<IResult> ListInstalled([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        Results.Ok((await integrationService.ListInstalledAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(i => i.ToJson()).ToList()));

    /// <summary>API: gỡ một tích hợp.</summary>
    [HttpDelete("api/workspaces/{slug}/integrations/{provider}/")]
    public Task<IResult> Uninstall([FromRoute] string slug, [FromRoute] string provider) =>
        Run(HttpContext, async () =>
        {
            await integrationService.UninstallAsync(slug, provider.ToLowerInvariant(), HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        });
}
