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
public sealed class WorkspaceMembersController(
    MemberInviteService memberInviteService
) : WorkspaceExtrasControllerBase
{
    /// <summary>API: rời workspace.</summary>
    [HttpPost("api/workspaces/{slug}/members/leave/")]
    [LeaveWorkspaceErrors("Failed to leave workspace")]
    public async Task<IResult> LeaveWorkspace([FromRoute] string slug)
    {
        await memberInviteService.LeaveAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lấy một thành viên workspace.</summary>
    [HttpGet("api/workspaces/{slug}/members/{pk}/")]
    [MemberErrors("Failed to get member")]
    public async Task<IResult> GetMember([FromRoute] string slug, [RouteGuid("Invalid member id")] Guid pk)
    {
        return Results.Ok((await memberInviteService.GetMemberAsync(slug, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: đổi vai trò thành viên workspace.</summary>
    [HttpPatch("api/workspaces/{slug}/members/{pk}/")]
    [MemberErrors("Failed to update member")]
    public async Task<IResult> UpdateMember([FromRoute] string slug, [RouteGuid("Invalid member id")] Guid pk, [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] UpdateMemberRoleRequest? b)
    {
        if (b?.Role is null)
        {
            return Invalid("role required");
        }
        return Results.Ok((await memberInviteService.UpdateMemberRoleAsync(slug, pk, HttpContext.Me().Id, b.Role.Value, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: gỡ thành viên khỏi workspace.</summary>
    [HttpDelete("api/workspaces/{slug}/members/{pk}/")]
    [MemberErrors("Failed to remove member")]
    public async Task<IResult> DeleteMember([FromRoute] string slug, [RouteGuid("Invalid member id")] Guid pk)
    {
        await memberInviteService.DeleteMemberAsync(slug, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: tham gia workspace bằng token.</summary>
    [HttpPost("api/workspaces/join/")]
    [JoinErrors("Failed to join workspace")]
    public async Task<IResult> JoinWorkspaces([JsonBody(IgnoreCase = true, NumbersFromStrings = true)] JoinWorkspaceRequest? b)
    {
        if (b is null || string.IsNullOrEmpty(b.Token))
        {
            return Invalid("token required");
        }
        return Results.Ok((await memberInviteService.JoinByTokenAsync(b.Token, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }
}
