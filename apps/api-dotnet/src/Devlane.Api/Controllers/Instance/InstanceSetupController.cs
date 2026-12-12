using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Auth;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Instance;
using Devlane.Application.Auth;
using Devlane.Application.Common;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Instance;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Instance;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using static Devlane.Api.Common.ApiResults;

namespace Devlane.Api.Controllers.Instance;

[ApiController]
[Authorize]
public sealed class InstanceSetupController(
    IUserStore userStore,
    InstanceAccountService instanceAccountService,
    IInstanceAdminStore instanceAdminStore,
    IInstanceSettingStore instanceSettingStore,
    IInstanceSettings instanceSettings,
    AppConfig appConfig
) : InstanceControllerBase
{
    /// <summary>API: thiết lập instance lần đầu và tạo quản trị viên.</summary>
    [HttpPost("api/instance/setup/")]
    [AllowAnonymous]
    public async Task<IResult> Setup([JsonBody(IgnoreCase = true, NumbersFromStrings = true)] SetupRequest? b)
    {
        var ct = HttpContext.RequestAborted;
        if (await userStore.CountAsync(ct) > 0)
        {
            return Err(403, "Instance is already set up");
        }
        if (b is null || string.IsNullOrWhiteSpace(b.FirstName) || string.IsNullOrWhiteSpace(b.LastName) ||
            !InstanceAccountService.IsValidEmail(b.Email) || (b.Password?.Length ?? 0) < 8)
        {
            return BadReq("first_name, last_name, a valid email and a password of at least 8 characters are required");
        }
        User user;
        try
        {
            user = await instanceAccountService.CreateUserAsync(b.Email!, b.FirstName, b.LastName, b.Password!, ct);
        }
        catch (PasswordTooWeakException)
        {
            return Err(400, InstanceAccountService.WeakMessage);
        }
        catch (EmailTakenException)
        {
            return Err(409, "Email already registered");
        }
        var sessionKey = await instanceAccountService.StartSessionAsync(user.Id, ct);

        await instanceAdminStore.CreateAsync(user.Id, Roles.Owner, true, ct);
        var name = b.CompanyName?.Trim() ?? "";
        if (name == "")
        {
            name = user.DisplayName ?? "";
        }
        await instanceSettingStore.UpsertAsync("general", new JsonObject
        {
            ["instance_id"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(12)).ToLowerInvariant(),
            ["admin_email"] = b.Email,
            ["instance_name"] = name,
            ["only_admin_can_create_workspace"] = false,
        }, ct);

        Response.Cookies.Append(SessionAuth.CookieName, sessionKey, CookieOpts(HttpContext, TimeSpan.FromDays(SessionPolicy.ExpireDays)));
        return Results.Json(UserJson(user), statusCode: 201);
    }

    /// <summary>API: trả về các phương thức đăng nhập đang bật.</summary>
    [HttpGet("auth/config/")]
    [AllowAnonymous]
    public async Task<IResult> GetAuthConfig()
    {
        var ct = HttpContext.RequestAborted;
        var baseUrl = appConfig.ApiPublicUrl.Trim().TrimEnd('/');
        if (baseUrl == "")
        {
            var scheme = Request.IsHttps || string.Equals(Request.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase) ? "https" : "http";
            baseUrl = $"{scheme}://{Request.Host}";
        }
        var o = new Dictionary<string, object?>
        {
            ["is_email_password_enabled"] = true,
            ["is_magic_code_enabled"] = false,
            ["enable_signup"] = false,
            ["is_smtp_configured"] = await instanceSettings.IsSmtpConfiguredAsync(ct),
            ["is_google_enabled"] = false,
            ["is_github_enabled"] = false,
            ["is_gitlab_enabled"] = false,
            ["is_workspace_creation_disabled"] = await instanceSettings.OnlyAdminCanCreateWorkspaceAsync(ct),
            ["oauth_redirect_base"] = baseUrl,
        };
        var js = (Environment.GetEnvironmentVariable("FRONTEND_PUBLIC_URL") ?? "").Trim();
        if (js == "")
        {
            js = appConfig.AppBaseUrl.Trim();
        }
        js = js.TrimEnd('/');
        if (js != "")
        {
            o["oauth_js_origin"] = js;
        }
        return Results.Ok(o);
    }

    /// <summary>API: đặt mật khẩu lần đầu cho người dùng hiện tại.</summary>
    [HttpPost("auth/set-password/")]
    public async Task<IResult> SetPassword([JsonBody(IgnoreCase = true, NumbersFromStrings = true)] SetPasswordRequest? b)
    {
        if (b is null || (b.Password?.Length ?? 0) < 8)
        {
            return BadReq("password (min 8) is required");
        }
        var me = HttpContext.Me();
        try
        {
            await instanceAccountService.SetPasswordAsync(me.Id, b.Password!, SessionAuth.SessionKey(HttpContext), HttpContext.RequestAborted);
        }
        catch (PasswordTooWeakException)
        {
            return Err(400, InstanceAccountService.WeakMessage);
        }
        catch (PasswordAlreadySetException)
        {
            return Err(400, "Password is already set. Use change-password instead.");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to set password");
        }
        me.IsPasswordAutoset = false;
        return Results.Ok(UserJson(me));
    }
}
