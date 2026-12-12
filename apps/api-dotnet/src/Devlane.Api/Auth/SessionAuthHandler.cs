using System.Security.Claims;
using System.Text.Encodings.Web;
using Devlane.Api.Features.WorkspaceExtras;
using Devlane.Api.Models;
using Devlane.Api.Services;
using Devlane.Api.Stores;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Devlane.Api.Auth;

public static class SessionAuth
{
    public const string Scheme = "Session";
    public const string CookieName = "session_id";
    public const string UserItemKey = "user";

    public static User? GetUser(this HttpContext c) => c.Items[UserItemKey] as User;

    public static string SessionKey(HttpContext c)
    {
        if (c.Request.Cookies.TryGetValue(CookieName, out var k) && k != "") return k;
        var h = c.Request.Headers.Authorization.ToString();
        return h.Length > 7 && h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? h[7..].Trim() : "";
    }
}

/// <summary>
/// Port of middleware.RequireAuth. Order: session cookie; then the Authorization Bearer value, first as an API token
/// (hash lookup, active + unexpired, active user, last_used stamped) and only if that does not match as a raw session key.
/// A workspace-scoped API token may only reach routes whose {slug} is its own workspace; every other route (including
/// routes without a slug) is answered 403 "Token is scoped to a different workspace".
/// </summary>
public sealed class SessionAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, AuthService auth,
    ApiTokenStore apiTokens, UserStore users, WorkspaceStore workspaces)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string ScopeDeniedKey = "token_scope_denied";

    private AuthenticateResult Ok(User user)
    {
        Context.Items[SessionAuth.UserItemKey] = user;
        var id = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(id), Scheme.Name));
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var ct = Context.RequestAborted;
        if (Request.Cookies.TryGetValue(SessionAuth.CookieName, out var cookie) && cookie != "")
        {
            var u = await auth.UserFromSessionAsync(cookie, ct);
            if (u is not null) return Ok(u);
        }

        var h = Request.Headers.Authorization.ToString();
        if (h.Length > 7 && h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var bearer = h[7..].Trim();
            var tok = bearer == "" ? null : await apiTokens.GetActiveByHashAsync(ApiTokenStore.HashToken(bearer), ct);
            var tokUser = tok is null ? null : await users.GetByIdAsync(tok.UserId, ct);
            if (tok is not null && tokUser is { IsActive: true })
            {
                await apiTokens.UpdateLastUsedAsync(tok.Id, ct);
                if (tok.WorkspaceId is not null)
                {
                    var slug = Context.GetRouteValue("slug") as string ?? "";
                    var w = slug == "" ? null : await workspaces.GetBySlugAsync(slug, ct);
                    if (w is null || w.Id != tok.WorkspaceId)
                    {
                        Context.Items[ScopeDeniedKey] = true;
                        return AuthenticateResult.Fail("Token is scoped to a different workspace");
                    }
                }
                return Ok(tokUser);
            }
            var su = await auth.UserFromSessionAsync(bearer, ct);
            if (su is not null) return Ok(su);
        }
        return AuthenticateResult.NoResult();
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var denied = Context.Items.ContainsKey(ScopeDeniedKey);
        Response.StatusCode = denied ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
        await Response.WriteAsJsonAsync(new { error = denied ? "Token is scoped to a different workspace" : "Authentication required" });
    }
}
