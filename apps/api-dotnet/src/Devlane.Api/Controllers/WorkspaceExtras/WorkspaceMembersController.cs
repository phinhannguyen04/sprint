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
    public Task<IResult> LeaveWorkspace([FromRoute] string slug) =>
        Run(async () =>
        {
            await memberInviteService.LeaveAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to leave workspace", e => e switch
        {
            WorkspaceException { Code: WsError.NotFound } => Er(404, "Workspace not found"),
            WorkspaceException { Code: WsError.Forbidden } => Er(400, "Owner cannot leave"),
            _ => null,
        });

    /// <summary>API: lấy một thành viên workspace.</summary>
    [HttpGet("api/workspaces/{slug}/members/{pk}/")]
    public Task<IResult> GetMember([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Fr(Er(400, "Invalid member id"));
        }
        return Run(async () => Results.Ok((await memberInviteService.GetMemberAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Failed to get member", MemberMap);
    }

    /// <summary>API: đổi vai trò thành viên workspace.</summary>
    [HttpPatch("api/workspaces/{slug}/members/{pk}/")]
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
        return await Run(async () => Results.Ok((await memberInviteService.UpdateMemberRoleAsync(slug, id, HttpContext.Me().Id, b.Role.Value, HttpContext.RequestAborted)).ToJson()),
            "Failed to update member", MemberMap);
    }

    /// <summary>API: gỡ thành viên khỏi workspace.</summary>
    [HttpDelete("api/workspaces/{slug}/members/{pk}/")]
    public Task<IResult> DeleteMember([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Fr(Er(400, "Invalid member id"));
        }
        return Run(async () =>
{
    await memberInviteService.DeleteMemberAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
    return Results.NoContent();
},
            "Failed to remove member", MemberMap);
    }

    /// <summary>API: tham gia workspace bằng token.</summary>
    [HttpPost("api/workspaces/join/")]
    public async Task<IResult> JoinWorkspaces()
    {
        var b = await Body<JoinBody>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.Token))
        {
            return Invalid("token required");
        }
        return await Run(async () => Results.Ok((await memberInviteService.JoinByTokenAsync(b.Token, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Failed to join workspace", JoinMap);
    }
}
