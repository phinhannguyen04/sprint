using Devlane.Api.Auth;
using Devlane.Api.Features.Infra;
using Devlane.Api.Features.Instance;
using Devlane.Api.Models;
using Devlane.Api.Services;
using Devlane.Api.Stores;

namespace Devlane.Api.Endpoints;

public sealed record SignInRequest(string Email, string Password);
public sealed record CreateWorkspaceRequest(string? Name, string? Slug, string? OrganizationSize);
public sealed record UpdateWorkspaceRequest(string? Name, string? Slug, string? Logo);

public static class Endpoints
{
    // Trailing slashes are intentional: the web app's services expect them (see CLAUDE.md).
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/instance/setup-status/", async (UserStore users, CancellationToken ct) =>
            Results.Ok(new { setup_required = await users.CountAsync(ct) == 0 }));

        var auth = app.MapGroup("/auth");
        auth.MapPost("/sign-in/", async (SignInRequest req, AuthService svc, HttpContext ctx) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrEmpty(req.Password))
                return Results.BadRequest(new { error = "Invalid request" });
            try
            {
                var (key, user) = await svc.SignInAsync(req.Email, req.Password, ctx.RequestAborted);
                ctx.Response.Cookies.Append(SessionAuth.CookieName, key, CookieOpts(ctx, TimeSpan.FromDays(SessionStore.ExpireDays)));
                return Results.Ok(UserResponse(user));
            }
            catch (UserDeactivatedException)
            {
                return Results.Json(new { error = "Your account has been deactivated. Please contact the administrator.", error_code = "USER_ACCOUNT_DEACTIVATED" }, statusCode: 403);
            }
            catch (InvalidCredentialsException)
            {
                return Results.Json(new { error = "Invalid email or password" }, statusCode: 401);
            }
        }).RateLimit("signin", 20, TimeSpan.FromMinutes(15));

        auth.MapPost("/sign-out/", async (AuthService svc, HttpContext ctx) =>
        {
            var key = SessionAuth.SessionKey(ctx);
            if (key != "") await svc.SignOutAsync(key, ctx.RequestAborted);
            ctx.Response.Cookies.Delete(SessionAuth.CookieName, CookieOpts(ctx, null));
            return Results.NoContent();
        });

        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapGet("/users/me/", async (HttpContext ctx, IInstanceSettings settings) =>
        {
            var u = ctx.GetUser()!;
            var resp = UserResponse(u);
            resp["is_instance_admin"] = await settings.IsAdminAsync(u.Id, ctx.RequestAborted);
            return Results.Ok(resp);
        });
        MapWorkspaces(api);
    }

    private static IResult Err(int status, string msg) => Results.Json(new { error = msg }, statusCode: status);

    // Go maps NotFound and Forbidden to 404 on reads so workspace existence is not leaked.
    private static async Task<IResult> Ws(Func<Task<IResult>> action, string failMsg)
    {
        try { return await action(); }
        catch (WorkspaceException e) when (e.Code is WsError.NotFound or WsError.Forbidden) { return Err(404, "Workspace not found"); }
        catch (WorkspaceException e) when (e.Code == WsError.SlugInvalid) { return Err(400, "Invalid slug"); }
        catch (WorkspaceException e) when (e.Code == WsError.SlugTaken) { return Err(409, "Slug already in use"); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return Err(500, failMsg); }
    }

    private static void MapWorkspaces(RouteGroupBuilder api)
    {
        api.MapGet("/users/me/workspaces/", (WorkspaceService s, HttpContext c) => Ws(async () =>
            Results.Ok((await s.ListForUserAsync(c.GetUser()!.Id, c.RequestAborted)).Select(w => w.ToJson())), "Failed to list workspaces"));

        api.MapGet("/workspace-slug-check/", (string? slug, WorkspaceService s, HttpContext c) => Ws(async () =>
            Results.Ok(new { status = await s.SlugAvailableAsync(slug ?? "", c.RequestAborted) }), "Check failed"));

        api.MapPost("/workspaces/", (CreateWorkspaceRequest? b, WorkspaceService s, IInstanceSettings settings, HttpContext c) =>
        {
            if (b is null || string.IsNullOrWhiteSpace(b.Name)) return Task.FromResult(Err(400, "Invalid request"));
            return Ws(async () =>
            {
                // general.only_admin_can_create_workspace: when set and admin_email is non-empty, only that email may create.
                var general = await settings.GetAsync("general", c.RequestAborted);
                if (general?["only_admin_can_create_workspace"]?.GetValue<bool>() == true)
                {
                    var adminEmail = (general["admin_email"]?.GetValue<string>() ?? "").Trim().ToLowerInvariant();
                    var userEmail = (c.GetUser()!.Email ?? "").Trim().ToLowerInvariant();
                    if (adminEmail != "" && userEmail != adminEmail) return Err(403, "Only the instance admin can create workspaces");
                }
                return Results.Json((await s.CreateAsync(b.Name, b.Slug, b.OrganizationSize, c.GetUser()!.Id, c.RequestAborted)).ToJson(), statusCode: 201);
            }, "Failed to create workspace");
        });

        api.MapGet("/workspaces/{slug}/", (string slug, WorkspaceService s, HttpContext c) => Ws(async () =>
            Results.Ok((await s.GetBySlugAsync(slug, c.GetUser()!.Id, c.RequestAborted)).ToJson()), "Failed to get workspace"));

        api.MapPatch("/workspaces/{slug}/", (string slug, UpdateWorkspaceRequest? b, WorkspaceService s, HttpContext c) => Ws(async () =>
            Results.Ok((await s.UpdateAsync(slug, c.GetUser()!.Id,
                string.IsNullOrEmpty(b?.Name) ? null : b.Name, string.IsNullOrEmpty(b?.Slug) ? null : b.Slug, b?.Logo, c.RequestAborted)).ToJson()),
            "Failed to update workspace"));

        api.MapDelete("/workspaces/{slug}/", (string slug, WorkspaceService s, HttpContext c) => Ws(async () =>
        {
            await s.DeleteAsync(slug, c.GetUser()!.Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete workspace"));

        api.MapGet("/workspaces/{slug}/members/", (string slug, WorkspaceService s, HttpContext c) => Ws(async () =>
            Results.Ok((await s.ListMembersAsync(slug, c.GetUser()!.Id, c.RequestAborted)).Select(m => m.ToJson())), "Failed to list members"));
    }

    private static CookieOptions CookieOpts(HttpContext ctx, TimeSpan? maxAge) => new()
    {
        Path = "/", HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = ctx.Request.IsHttps, MaxAge = maxAge,
    };

    // Same JSON keys as Go userResponse (snake_case).
    private static Dictionary<string, object?> UserResponse(User u) => new()
    {
        ["id"] = u.Id.ToString(), ["email"] = u.Email, ["username"] = u.Username, ["first_name"] = u.FirstName ?? "",
        ["last_name"] = u.LastName ?? "", ["display_name"] = u.DisplayName ?? "", ["avatar"] = u.Avatar ?? "", ["cover_image"] = u.CoverImage ?? "",
        ["is_active"] = u.IsActive, ["is_onboarded"] = u.IsOnboarded, ["is_password_autoset"] = u.IsPasswordAutoset,
        ["date_joined"] = u.DateJoined, ["created_at"] = u.CreatedAt, ["updated_at"] = u.UpdatedAt, ["user_timezone"] = u.UserTimezone,
    };
}
