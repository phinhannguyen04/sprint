using Devlane.Api.Features.Infra;
using Devlane.Api.Features.Instance;
using Devlane.Api.Features.WorkspaceExtras;
using ApiH = Devlane.Api.Http.Api;
using Devlane.Api.Stores;

namespace Devlane.Api.Features.PublicAuth;

/// <summary>Unauthenticated routes that Go registers outside the auth group: invite landing page + email check.</summary>
public sealed class PublicAuthFeature : IFeature
{
    public sealed record TokenBody(string? Token);
    public sealed record EmailBody(string? Email);

    public void Register(IServiceCollection services, Config.AppConfig cfg) { }

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        // GET /api/invitations/by-token/?token=...
        root.MapGet("/api/invitations/by-token/", async (string? token, MemberInviteStore invites, CancellationToken ct) =>
        {
            token = (token ?? "").Trim();
            if (token == "") return ApiH.Err(400, "token required");
            var inv = await invites.GetInviteByTokenAsync(token, ct);
            if (inv is null) return ApiH.Err(404, "Invite not found or expired");
            var w = await invites.GetWorkspaceByIdAsync(inv.WorkspaceId, ct);
            if (w is null) return ApiH.Err(404, "Workspace not found");
            return Results.Ok(new { workspace_name = w.Name, workspace_slug = w.Slug, email = inv.Email, invitation_id = inv.Id.ToString() });
        }).AllowAnonymous();

        // POST /api/invitations/decline/ {token}: always 204 for unknown tokens (no enumeration)
        root.MapPost("/api/invitations/decline/", async (TokenBody? body, MemberInviteStore invites, CancellationToken ct) =>
        {
            var token = (body?.Token ?? "").Trim();
            if (token == "") return ApiH.Err(400, "token required");
            var inv = await invites.GetInviteByTokenAsync(token, ct);
            if (inv is not null) await invites.SoftDeleteInviteAsync(inv.Id, ct);
            return Results.NoContent();
        }).AllowAnonymous();

        // POST /auth/email-check/ (rate limited 30 / 15 min like Go)
        root.MapPost("/auth/email-check/", async (EmailBody? body, UserStore users, IInstanceSettings settings, CancellationToken ct) =>
        {
            var email = (body?.Email ?? "").Trim().ToLowerInvariant();
            if (email == "" || !email.Contains('@')) return ApiH.Err(400, "Invalid request");
            var exists = await users.GetByEmailAsync(email, ct) is not null;
            var auth = await settings.GetAsync("auth", ct);
            var allowPublicSignup = auth?["allow_public_signup"]?.GetValue<bool>() ?? true;
            return Results.Ok(new { existing = exists, status = "CREDENTIAL", allow_public_signup = allowPublicSignup });
        }).AllowAnonymous().RateLimit("emailcheck", 30, TimeSpan.FromMinutes(15));
    }
}
