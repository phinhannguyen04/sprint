using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Auth;
using Devlane.Application.Instance;
using Devlane.Application.Users;
using Devlane.Application.WorkspaceExtras;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Devlane.Api.Controllers.Auth;

/// <summary>Unauthenticated routes that Go registers outside the auth group: invite landing page + email check.</summary>
[ApiController]
[AllowAnonymous]
public sealed class InvitationTokensController(
    IMemberInviteStore memberInviteStore,
    IUserStore userStore,
    IInstanceSettings instanceSettings
) : ControllerBase
{
    public sealed record TokenBody(string? Token);
    public sealed record EmailBody(string? Email);

    /// <summary>API: lấy thông tin lời mời theo token.</summary>
    [HttpGet("api/invitations/by-token/")]
    public async Task<IResult> GetByToken([FromQuery] string? token, CancellationToken ct)
    {
        token = (token ?? "").Trim();
        if (token == "")
        {
            return ApiResults.Err(400, "token required");
        }
        var inv = await memberInviteStore.GetInviteByTokenAsync(token, ct);
        if (inv is null)
        {
            return ApiResults.Err(404, "Invite not found or expired");
        }
        var w = await memberInviteStore.GetWorkspaceByIdAsync(inv.WorkspaceId, ct);
        if (w is null)
        {
            return ApiResults.Err(404, "Workspace not found");
        }
        return Results.Ok(new { workspace_name = w.Name, workspace_slug = w.Slug, email = inv.Email, invitation_id = inv.Id.ToString() });
    }

    /// <summary>API: từ chối lời mời theo token.</summary>
    [HttpPost("api/invitations/decline/")]
    public async Task<IResult> Decline(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] TokenBody? body,
        CancellationToken ct
    )
    {
        var token = (body?.Token ?? "").Trim();
        if (token == "")
        {
            return ApiResults.Err(400, "token required");
        }
        var inv = await memberInviteStore.GetInviteByTokenAsync(token, ct);
        if (inv is not null)
        {
            await memberInviteStore.SoftDeleteInviteAsync(inv.Id, ct);
        }
        return Results.NoContent();
    }

    /// <summary>API: kiểm tra email đã có tài khoản hay chưa và phương thức đăng nhập.</summary>
    [HttpPost("auth/email-check/")]
    [RateLimit("emailcheck", 30, 15)]
    public async Task<IResult> CheckEmail(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EmailBody? body,
        CancellationToken ct
    )
    {
        var email = (body?.Email ?? "").Trim().ToLowerInvariant();
        if (email == "" || !email.Contains('@'))
        {
            return ApiResults.Err(400, "Invalid request");
        }
        var exists = await userStore.GetByEmailAsync(email, ct) is not null;
        var auth = await instanceSettings.GetAsync("auth", ct);
        var allowPublicSignup = auth?["allow_public_signup"]?.GetValue<bool>() ?? true;
        return Results.Ok(new { existing = exists, status = "CREDENTIAL", allow_public_signup = allowPublicSignup });
    }
}
