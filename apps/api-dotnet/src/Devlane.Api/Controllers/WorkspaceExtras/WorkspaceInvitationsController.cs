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
public sealed class WorkspaceInvitationsController(
    MemberInviteService memberInviteService
) : WorkspaceExtrasControllerBase
{
    /// <summary>API: liệt kê lời mời của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/invitations/")]
    public Task<IResult> ListInvitations([FromRoute] string slug) =>
        Run(async () =>
        Results.Ok((await memberInviteService.ListInvitesAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(i => i.ToJson())), "Failed to list invitations", Ws404);

    /// <summary>API: tạo lời mời vào workspace.</summary>
    [HttpPost("api/workspaces/{slug}/invitations/")]
    public async Task<IResult> CreateInvitation([FromRoute] string slug)
    {
        var b = await Body<InviteBody>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.Email))
        {
            return Invalid("email required");
        }
        var role = b.Role is null or 0 ? (short)10 : b.Role.Value;
        return await Run(async () => Results.Json((await memberInviteService.CreateInviteAsync(slug, HttpContext.Me().Id, b.Email, role, HttpContext.RequestAborted)).ToJson(), statusCode: 201),
            "Failed to create invite", InviteMap);
    }

    /// <summary>API: lấy một lời mời.</summary>
    [HttpGet("api/workspaces/{slug}/invitations/{pk}/")]
    public Task<IResult> GetInvitation([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Fr(Er(400, "Invalid invite id"));
        }
        return Run(async () => Results.Ok((await memberInviteService.GetInviteAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Failed to get invite", InviteMap);
    }

    /// <summary>API: thu hồi lời mời.</summary>
    [HttpDelete("api/workspaces/{slug}/invitations/{pk}/")]
    public Task<IResult> DeleteInvitation([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Fr(Er(400, "Invalid invite id"));
        }
        return Run(async () =>
{
    await memberInviteService.DeleteInviteAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted);
    return Results.NoContent();
},
            "Failed to delete invite", InviteMap);
    }

    /// <summary>API: chấp nhận lời mời.</summary>
    [HttpPost("api/workspaces/{slug}/invitations/{pk}/join/")]
    public Task<IResult> AcceptInvitation([FromRoute] string slug, [FromRoute] string pk)
    {
        if (!Guid.TryParse(pk, out var id))
        {
            return Fr(Er(400, "Invalid invite id"));
        }
        return Run(async () => Results.Ok((await memberInviteService.JoinByInviteIdAsync(slug, id, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Failed to join workspace", JoinMap);
    }

    /// <summary>API: liệt kê lời mời của người dùng hiện tại.</summary>
    [HttpGet("api/users/me/workspaces/invitations/")]
    public Task<IResult> ListMyInvitations() =>
        Run(async () =>
        {
            var list = await memberInviteService.ListUserInvitationsAsync(HttpContext.Me().Id, HttpContext.RequestAborted);
            return list is null ? Results.Text("null", "application/json") : Results.Ok(list.Select(i => i.ToJson()));
        }, "Failed to list invitations");
}
