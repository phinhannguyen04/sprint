using System.Globalization;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.WorkspaceExtras;
using Devlane.Api.Errors;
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
    [ExtrasErrors("Failed to list tokens")]
    public async Task<IResult> ListTokens() =>
        Results.Ok(new { tokens = (await apiTokenService.ListMineAsync(HttpContext.Me().Id, HttpContext.RequestAborted)).Select(TokenJson) });

    /// <summary>API: tạo API token cá nhân.</summary>
    [HttpPost("api/users/me/tokens/")]
    [ExtrasErrors("Failed to create token")]
    public async Task<IResult> CreateToken([JsonBody(IgnoreCase = true, NumbersFromStrings = true)] CreateApiTokenRequest? b)
    {
        if (b is null || string.IsNullOrEmpty(b.Label))
        {
            return Invalid("label required");
        }
        var (at, err) = ParseExpiry(b);
        if (err is not null)
        {
            return err;
        }
        return Results.Json(CreatedTokenJson(await apiTokenService.CreateMineAsync(HttpContext.Me().Id, b.Label, b.Description, at, HttpContext.RequestAborted), b, at), statusCode: 201);
    }

    /// <summary>API: thu hồi API token cá nhân.</summary>
    [HttpDelete("api/users/me/tokens/{id}/")]
    [ExtrasErrors("Failed to revoke token")]
    public async Task<IResult> DeleteToken([RouteGuid("Invalid token ID")] Guid id)
    {
        return await apiTokenService.RevokeMineAsync(id, HttpContext.Me().Id, HttpContext.RequestAborted) ? Results.NoContent() : Err(404, "Token not found");
    }

    /// <summary>API: liệt kê API token của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/tokens/")]
    [WorkspaceTokenErrors("Failed to list tokens")]
    public async Task<IResult> ListWorkspaceTokens([FromRoute] string slug) =>
        Results.Ok(new { tokens = (await apiTokenService.ListWorkspaceAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(TokenJson) });

    /// <summary>API: tạo API token cho workspace.</summary>
    [HttpPost("api/workspaces/{slug}/tokens/")]
    [WorkspaceTokenErrors("Failed to create token")]
    public async Task<IResult> CreateWorkspaceToken([FromRoute] string slug, [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] CreateApiTokenRequest? b)
    {
        if (b is null || string.IsNullOrEmpty(b.Label))
        {
            return Invalid("label required");
        }
        var (at, err) = ParseExpiry(b);
        if (err is not null)
        {
            return err;
        }
        return Results.Json(CreatedTokenJson(await apiTokenService.CreateWorkspaceAsync(slug, HttpContext.Me().Id, b.Label, b.Description, at, HttpContext.RequestAborted), b, at), statusCode: 201);
    }

    /// <summary>API: thu hồi API token của workspace.</summary>
    [HttpDelete("api/workspaces/{slug}/tokens/{id}/")]
    [WorkspaceTokenErrors("Failed to revoke token")]
    public async Task<IResult> DeleteWorkspaceToken([FromRoute] string slug, [RouteGuid("Invalid token ID")] Guid id)
    {
        await apiTokenService.RevokeWorkspaceAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
