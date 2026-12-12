using System.Text.Json.Nodes;
using Devlane.Api.Auth;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Auth;
using Devlane.Api.Contracts.Workspaces;
using Devlane.Application.Auth;
using Devlane.Application.Instance;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Devlane.Api.Controllers;

[ApiController]
[AllowAnonymous]
public sealed class AuthController(
    AuthService authService
) : CoreControllerBase
{
    /// <summary>API: đăng nhập bằng email, mật khẩu và đặt cookie phiên.</summary>
    [HttpPost("auth/sign-in/")]
    [RateLimit("signin", 20, 15)]
    public async Task<IResult> SignIn(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SignInRequest? req
    )
    {
        if (req is null || string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrEmpty(req.Password))
        {
            return Results.BadRequest(new { error = "Invalid request" });
        }
        try
        {
            var (key, user) = await authService.SignInAsync(req.Email, req.Password, HttpContext.RequestAborted);
            Response.Cookies.Append(SessionAuth.CookieName, key, CookieOpts(HttpContext, TimeSpan.FromDays(SessionPolicy.ExpireDays)));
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
    }

    /// <summary>API: đăng xuất và xoá cookie phiên.</summary>
    [HttpPost("auth/sign-out/")]
    public async Task<IResult> SignOutSession()
    {
        var key = SessionAuth.SessionKey(HttpContext);
        if (key != "")
        {
            await authService.SignOutAsync(key, HttpContext.RequestAborted);
        }
        Response.Cookies.Delete(SessionAuth.CookieName, CookieOpts(HttpContext, null));
        return Results.NoContent();
    }
}
