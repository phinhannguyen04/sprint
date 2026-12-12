using Devlane.Api.Errors;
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
    public async Task<IResult> GetMember([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Er(400, "Invalid member id");
        }
        return Results.Ok((await memberInviteService.GetMemberAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: đổi vai trò thành viên workspace.</summary>
    [HttpPatch("api/workspaces/{slug}/members/{pk}/")]
    [MemberErrors("Failed to update member")]
    public async Task<IResult> UpdateMember([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Er(400, "Invalid member id");
        }
        var b = await Body<RoleBody>(HttpContext);
        if (b?.Role is null)
        {
            return Invalid("role required");
        }
        return Results.Ok((await memberInviteService.UpdateMemberRoleAsync(slug, id, HttpContext.Me().Id, b.Role.Value, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: gỡ thành viên khỏi workspace.</summary>
    [HttpDelete("api/workspaces/{slug}/members/{pk}/")]
    [MemberErrors("Failed to remove member")]
    public async Task<IResult> DeleteMember([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Er(400, "Invalid member id");
        }
        await memberInviteService.DeleteMemberAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: tham gia workspace bằng token.</summary>
    [HttpPost("api/workspaces/join/")]
    [JoinErrors("Failed to join workspace")]
    public async Task<IResult> JoinWorkspaces()
    {
        var b = await Body<JoinBody>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.Token))
        {
            return Invalid("token required");
        }
        return Results.Ok((await memberInviteService.JoinByTokenAsync(b.Token, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
    }
}
