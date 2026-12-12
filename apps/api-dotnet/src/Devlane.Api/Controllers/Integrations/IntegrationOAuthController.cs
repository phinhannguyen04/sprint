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
public sealed class IntegrationOAuthController(
    IntegrationService integrationService,
    AppConfig appConfig,
    ILoggerFactory loggerFactory
) : IntegrationsControllerBase
{
    /// <summary>API: chuyển hướng sang GitHub để cài GitHub App.</summary>
    [HttpGet("auth/github-app/install")]
    public async Task<IResult> InstallGitHub()
    {
        var slug = ((string?)Request.Query["workspace"] ?? "").Trim();
        if (slug == "")
        {
            return Err(400, "workspace query param is required");
        }
        var appName = await integrationService.GitHubAppNameAsync(HttpContext.RequestAborted);
        if (appName == "")
        {
            return Err(400, "GitHub App is not configured. Ask an instance admin to set the github_app section.");
        }
        var state = NewState(slug);
        Response.Cookies.Append("github_app_state", state, Cookie(HttpContext, 600));
        return Results.Redirect("https://github.com/apps/" + Uri.EscapeDataString(appName) + "/installations/new?state=" + QueryEscape(state), permanent: false, preserveMethod: true);
    }

    /// <summary>API: callback sau khi cài GitHub App, kiểm tra state và lưu tích hợp.</summary>
    [HttpGet("auth/github-app/callback")]
    public async Task<IResult> GitHubCallback()
    {
        var instStr = (string?)Request.Query["installation_id"] ?? "";
        var stateRaw = (string?)Request.Query["state"] ?? "";
        Request.Cookies.TryGetValue("github_app_state", out var cookieVal);
        ClearCookie(HttpContext, "github_app_state");
        if (string.IsNullOrEmpty(cookieVal) || cookieVal != stateRaw)
        {
            return Redirect(appConfig, "", "github", "GitHub App install state mismatch");
        }
        var parts = stateRaw.Split(':', 2);
        if (parts.Length != 2)
        {
            return Redirect(appConfig, "", "github", "Invalid GitHub App install state");
        }
        var slug = parts[1];
        if (!long.TryParse(instStr, out var installationId) || installationId <= 0)
        {
            return Redirect(appConfig, slug, "github", "Missing installation_id from GitHub");
        }
        try
        {
            await integrationService.InstallGitHubAsync(slug, HttpContext.Me().Id, installationId, HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            loggerFactory.CreateLogger("Integrations").LogError("github app install failed workspace={Slug} installation_id={Id}: {Error}", slug, installationId, e.Message);
            return Redirect(appConfig, slug, "github", "Failed to complete GitHub App install: " + e.Message);
        }
        return Redirect(appConfig, slug, "github", "");
    }

    /// <summary>API: chuyển hướng sang Slack để cấp quyền.</summary>
    [HttpGet("auth/slack/install")]
    public async Task<IResult> InstallSlack()
    {
        var slug = ((string?)Request.Query["workspace"] ?? "").Trim();
        if (slug == "")
        {
            return Err(400, "workspace query param is required");
        }
        var state = NewState(slug);
        Response.Cookies.Append("slack_app_state", state, Cookie(HttpContext, 600));
        var (clientId, _) = await integrationService.SlackAppAsync(HttpContext.RequestAborted);
        if (clientId == "")
        {
            return Err(400, "Slack App is not configured. Ask an instance admin to set the slack_app section.");
        }
        var redirectUri = appConfig.ApiPublicUrl + "/auth/slack/callback";
        // url.Values.Encode() order: sorted by key.
        var url = "https://slack.com/oauth/v2/authorize?client_id=" + QueryEscape(clientId) + "&redirect_uri=" + QueryEscape(redirectUri) +
                  "&scope=" + QueryEscape("chat:write,channels:read,groups:read") + "&state=" + QueryEscape(state);
        return Results.Redirect(url); // 302
    }

    /// <summary>API: callback OAuth của Slack, đổi code lấy token và lưu tích hợp.</summary>
    [HttpGet("auth/slack/callback")]
    public async Task<IResult> SlackCallback()
    {
        var code = (string?)Request.Query["code"] ?? "";
        var stateRaw = (string?)Request.Query["state"] ?? "";
        Request.Cookies.TryGetValue("slack_app_state", out var cookieVal);
        ClearCookie(HttpContext, "slack_app_state");
        if (string.IsNullOrEmpty(cookieVal) || cookieVal != stateRaw)
        {
            return Redirect(appConfig, "", "slack", "Slack App install state mismatch");
        }
        var parts = stateRaw.Split(':', 2);
        if (parts.Length != 2)
        {
            return Redirect(appConfig, "", "slack", "Invalid Slack App install state");
        }
        var slug = parts[1];
        var (clientId, secret) = await integrationService.SlackAppAsync(HttpContext.RequestAborted);
        string token;
        try
        {
            token = await HttpContext.RequestServices.GetRequiredService<ISlackClient>().ExchangeCodeAsync(clientId, secret, code, appConfig.ApiPublicUrl + "/auth/slack/callback", HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Redirect(appConfig, slug, "slack", "Failed to exchange Slack code: " + e.Message);
        }
        try
        {
            await integrationService.InstallSlackAsync(slug, HttpContext.Me().Id, token, HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Redirect(appConfig, slug, "slack", "Failed to save Slack integration: " + e.Message);
        }
        return Redirect(appConfig, slug, "slack", "");
    }
}
