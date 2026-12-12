using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Webhooks;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.WorkspaceExtras;

[ApiController]
[Authorize]
public sealed class ApiTokensController(
    ApiTokenService apiTokenService
) : WorkspaceExtrasControllerBase
{
    /// <summary>API: liệt kê API token cá nhân.</summary>
    [HttpGet("api/users/me/tokens/")]
    public Task<IResult> ListTokens() =>
        Run(async () =>
        Results.Ok(new { tokens = (await apiTokenService.ListMineAsync(HttpContext.Me().Id, HttpContext.RequestAborted)).Select(TokenJson) }), "Failed to list tokens");

    /// <summary>API: tạo API token cá nhân.</summary>
    [HttpPost("api/users/me/tokens/")]
    public async Task<IResult> CreateToken()
    {
        var b = await Body<TokenBody>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.Label))
        {
            return Invalid("label required");
        }
        var (at, err) = ParseExpiry(b);
        if (err is not null)
        {
            return err;
        }
        return await Run(async () =>
            Results.Json(CreatedTokenJson(await apiTokenService.CreateMineAsync(HttpContext.Me().Id, b.Label, b.Description, at, HttpContext.RequestAborted), b, at), statusCode: 201),
            "Failed to create token");
    }

    /// <summary>API: thu hồi API token cá nhân.</summary>
    [HttpDelete("api/users/me/tokens/{id}/")]
    public Task<IResult> DeleteToken([FromRoute] string id)
    {
        if (!Guid.TryParse(id, out var tid))
        {
            return Fr(Er(400, "Invalid token ID"));
        }
        return Run(async () => await apiTokenService.RevokeMineAsync(tid, HttpContext.Me().Id, HttpContext.RequestAborted) ? Results.NoContent() : Er(404, "Token not found"),
            "Failed to revoke token");
    }

    /// <summary>API: liệt kê API token của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/tokens/")]
    public Task<IResult> ListWorkspaceTokens([FromRoute] string slug) =>
        Run(async () =>
        Results.Ok(new { tokens = (await apiTokenService.ListWorkspaceAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(TokenJson) }),
        "Failed to list tokens", WsTokenMap);

    /// <summary>API: tạo API token cho workspace.</summary>
    [HttpPost("api/workspaces/{slug}/tokens/")]
    public async Task<IResult> CreateWorkspaceToken([FromRoute] string slug)
    {
        var b = await Body<TokenBody>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.Label))
        {
            return Invalid("label required");
        }
        var (at, err) = ParseExpiry(b);
        if (err is not null)
        {
            return err;
        }
        return await Run(async () =>
            Results.Json(CreatedTokenJson(await apiTokenService.CreateWorkspaceAsync(slug, HttpContext.Me().Id, b.Label, b.Description, at, HttpContext.RequestAborted), b, at), statusCode: 201),
            "Failed to create token", WsTokenMap);
    }

    /// <summary>API: thu hồi API token của workspace.</summary>
    [HttpDelete("api/workspaces/{slug}/tokens/{id}/")]
    public Task<IResult> DeleteWorkspaceToken([FromRoute] string slug, [FromRoute] string id)
    {
        if (!Guid.TryParse(id, out var tid))
        {
            return Fr(Er(400, "Invalid token ID"));
        }
        return Run(async () =>
{
    await apiTokenService.RevokeWorkspaceAsync(slug, tid, HttpContext.Me().Id, HttpContext.RequestAborted);
    return Results.NoContent();
},
            "Failed to revoke token", WsTokenMap);
    }
}
