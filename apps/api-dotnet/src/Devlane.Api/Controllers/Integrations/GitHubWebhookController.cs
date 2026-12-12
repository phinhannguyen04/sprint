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
[AllowAnonymous]
public sealed class GitHubWebhookController(
    IntegrationService integrationService,
    GithubEventService githubEventService,
    ILoggerFactory loggerFactory
) : IntegrationsControllerBase
{
    /// <summary>API: nhận webhook từ GitHub và xác minh chữ ký.</summary>
    [HttpPost("webhooks/github")]
    public async Task<IResult> Receive()
    {
        const int max = 25 << 20;
        var log = loggerFactory.CreateLogger("GitHubWebhook");
        byte[] body;
        try
        {
            using var ms = new MemoryStream();
            var buf = new byte[81920];
            int n;
            while ((n = await Request.Body.ReadAsync(buf, HttpContext.RequestAborted)) > 0)
            {
                ms.Write(buf, 0, n);
                if (ms.Length > max)
                {
                    return Err(413, "Payload too large");
                }
            }
            body = ms.ToArray();
        }
        catch (Exception e) when (e is IOException or BadHttpRequestException)
        {
            return Err(400, "Failed to read body");
        }

        var secret = await integrationService.GitHubWebhookSecretAsync(HttpContext.RequestAborted);
        var sigErr = GitHubSignature.Verify(secret, body, Request.Headers["X-Hub-Signature-256"].ToString());
        if (sigErr is not null)
        {
            log.LogWarning("github webhook signature verification failed: {Error} delivery={Delivery}", sigErr, Request.Headers["X-GitHub-Delivery"].ToString());
            return Err(401, "Signature verification failed");
        }
        var evt = Request.Headers["X-GitHub-Event"].ToString();
        var delivery = Request.Headers["X-GitHub-Delivery"].ToString();
        if (evt == "" || delivery == "")
        {
            return Err(400, "Missing event headers");
        }
        try
        {
            await githubEventService.HandleAsync(evt, delivery, body, HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning("github webhook processing error event={Event}: {Error}", evt, e.Message);
        }
        return Results.Ok(new { ok = true }); // always 200: failures are recorded in github_webhook_events
    }
}
