using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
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
public sealed class IntegrationsController(
    IntegrationService integrationService
) : IntegrationsControllerBase
{
    /// <summary>API: liệt kê các tích hợp được hỗ trợ.</summary>
    [HttpGet("api/integrations/")]
    [IntegrationErrors]
    public async Task<IResult> ListAvailable() =>
        Results.Ok((await integrationService.ListAvailableAsync(HttpContext.RequestAborted)).Select(i => i.ToResponse()).ToList());

    /// <summary>API: liệt kê các tích hợp đã cài.</summary>
    [HttpGet("api/workspaces/{slug}/integrations/")]
    [IntegrationErrors]
    public async Task<IResult> ListInstalled([FromRoute] string slug) =>
        Results.Ok((await integrationService.ListInstalledAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(i => i.ToResponse()).ToList());

    /// <summary>API: gỡ một tích hợp.</summary>
    [HttpDelete("api/workspaces/{slug}/integrations/{provider}/")]
    [IntegrationErrors]
    public async Task<IResult> Uninstall([FromRoute] string slug, [FromRoute] string provider)
    {
        await integrationService.UninstallAsync(slug, provider.ToLowerInvariant(), HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
