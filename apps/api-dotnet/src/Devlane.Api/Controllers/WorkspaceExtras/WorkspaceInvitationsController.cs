using System.Globalization;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.WorkspaceExtras;
using Devlane.Api.Errors;
using Devlane.Application.Users;
using Devlane.Application.Webhooks;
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
public sealed class WorkspaceInvitationsController(
    MemberInviteService memberInviteService
) : WorkspaceExtrasControllerBase
{
    /// <summary>API: liệt kê lời mời của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/invitations/")]
    [WorkspaceScopedErrors("Failed to list invitations")]
    public async Task<IResult> ListInvitations([FromRoute] string slug) =>
        Results.Ok((await memberInviteService.ListInvitesAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(i => i.ToResponse()));

    /// <summary>API: tạo lời mời vào workspace.</summary>
    [HttpPost("api/workspaces/{slug}/invitations/")]
    [InviteErrors("Failed to create invite")]
    public async Task<IResult> CreateInvitation([FromRoute] string slug, [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] CreateWorkspaceInvitationRequest? b)
    {
        if (b is null || string.IsNullOrEmpty(b.Email))
        {
            return Invalid("email required");
        }
        var role = b.Role is null or 0 ? (short)10 : b.Role.Value;
        return Results.Json((await memberInviteService.CreateInviteAsync(slug, HttpContext.Me().Id, b.Email, role, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một lời mời.</summary>
    [HttpGet("api/workspaces/{slug}/invitations/{pk}/")]
    [InviteErrors("Failed to get invite")]
    public async Task<IResult> GetInvitation([FromRoute] string slug, [RouteGuid("Invalid invite id")] Guid pk)
    {
        return Results.Ok((await memberInviteService.GetInviteAsync(slug, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: thu hồi lời mời.</summary>
    [HttpDelete("api/workspaces/{slug}/invitations/{pk}/")]
    [InviteErrors("Failed to delete invite")]
    public async Task<IResult> DeleteInvitation([FromRoute] string slug, [RouteGuid("Invalid invite id")] Guid pk)
    {
        await memberInviteService.DeleteInviteAsync(slug, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: chấp nhận lời mời.</summary>
    [HttpPost("api/workspaces/{slug}/invitations/{pk}/join/")]
    [JoinErrors("Failed to join workspace")]
    public async Task<IResult> AcceptInvitation([FromRoute] string slug, [RouteGuid("Invalid invite id")] Guid pk)
    {
        return Results.Ok((await memberInviteService.JoinByInviteIdAsync(slug, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: liệt kê lời mời của người dùng hiện tại.</summary>
    [HttpGet("api/users/me/workspaces/invitations/")]
    [ExtrasErrors("Failed to list invitations")]
    public async Task<IResult> ListMyInvitations()
    {
        var list = await memberInviteService.ListUserInvitationsAsync(HttpContext.Me().Id, HttpContext.RequestAborted);
        return list is null ? Results.Text("null", "application/json") : Results.Ok(list.Select(i => i.ToResponse()));
    }
}
