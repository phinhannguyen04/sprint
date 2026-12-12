using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Auth;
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
public sealed class InstanceAdminController(
    InstanceSettingsService instanceSettingsService,
    ISmtpTester smtpTester,
    ILoggerFactory loggerFactory,
    IInstanceSettings instanceSettings,
    IUnsplashClient unsplashClient,
    InstanceAccountService instanceAccountService,
    IWorkspaceStore workspaceStore,
    IAccountStore accountStore,
    IUserStore userStore,
    IInstanceAdminStore instanceAdminStore
) : InstanceControllerBase
{
    /// <summary>API: lấy toàn bộ cài đặt instance (quản trị).</summary>
    [HttpGet("api/instance/settings/")]
    public async Task<IResult> ListSettings()
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        try
        {
            return Results.Ok(await instanceSettingsService.GetAllDecryptedAsync(HttpContext.RequestAborted));
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to load settings");
        }
    }

    /// <summary>API: cập nhật một nhóm cài đặt (quản trị).</summary>
    [HttpPatch("api/instance/settings/{key}")]
    public async Task<IResult> UpdateSetting([FromRoute] string key)
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        key = key.Trim().ToLowerInvariant();
        if (key == "" || !InstanceSettingsService.SectionKeys.Contains(key))
        {
            return Err(400, "Invalid settings key");
        }
        JsonObject? req;
        try
        {
            req = (await Request.ReadFromJsonAsync<JsonObject>(HttpContext.RequestAborted))?["value"] as JsonObject;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            req = null;
        }
        if (req is null)
        {
            return BadReq("value is required");
        }
        try
        {
            var saved = await instanceSettingsService.UpdateAsync(key, req, HttpContext.RequestAborted);
            return Results.Ok(new Dictionary<string, object?> { ["key"] = key, ["value"] = saved });
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to save settings");
        }
    }

    /// <summary>API: gửi email thử (quản trị).</summary>
    [HttpPost("api/instance/settings/email/test")]
    public async Task<IResult> SendTestEmail()
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        var b = await Body<TestEmailRequest>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.Host) || string.IsNullOrEmpty(b.Port) || !InstanceAccountService.IsValidEmail(b.SenderEmail) || string.IsNullOrEmpty(b.Security))
        {
            return Results.Json(new Dictionary<string, object?> { ["error"] = "Invalid email settings", ["detail"] = "host, port, sender_email, security are required" }, statusCode: 400);
        }
        var host = b.Host.Trim();
        if (host == "")
        {
            return Err(400, "SMTP host is required");
        }
        if (!int.TryParse(b.Port.Trim(), out var port) || port < 1 || port > 65535)
        {
            return Err(400, "SMTP port must be between 1 and 65535");
        }
        var security = b.Security.Trim();
        if (security is not ("TLS" or "SSL" or "None"))
        {
            return Err(400, "Invalid email security setting");
        }
        var me = HttpContext.Me();
        if (me.Email is null || me.Email.Trim() == "")
        {
            return Err(400, "Your account does not have an email address");
        }
        var recipient = me.Email.Trim();
        var sender = b.SenderEmail!.Trim();
        try
        {
            await smtpTester.SendTestAsync(host, port, security, b.Username, b.Password, sender, recipient, HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            loggerFactory.CreateLogger("Instance").LogError(e, "send SMTP test email to {Recipient}", recipient);
            return Err(502, "Failed to send test email. Check the SMTP settings and server logs.");
        }
        return Results.Ok(new { message = "Test email sent" });
    }

    /// <summary>API: tìm ảnh trên Unsplash.</summary>
    [HttpGet("api/instance/unsplash/search")]
    public async Task<IResult> SearchUnsplash([FromQuery] string? q)
    {
        var ct = HttpContext.RequestAborted;
        var row = await instanceSettings.GetAsync("image", ct);
        if (row is null)
        {
            return Err(400, "Unsplash is not configured");
        }
        var dec = InstanceSettingsService.DecryptSecrets("image", row);
        var keyVal = (dec["unsplash_access_key"] as JsonValue)?.TryGetValue<string>(out var k) == true ? k!.Trim() : "";
        if (keyVal == "")
        {
            return Err(400, "Unsplash is not configured");
        }
        q = (q ?? "").Trim();
        if (q == "")
        {
            return Results.Ok(new { results = Array.Empty<object>() });
        }
        try
        {
            var (success, doc) = await unsplashClient.SearchPhotosAsync(q, keyVal, ct);
            if (!success)
            {
                return Err(502, "Unsplash search failed");
            }
            var results = new List<object>();
            foreach (var p in doc?["results"] as JsonArray ?? [])
            {
                var urls = p?["urls"];
                var u = urls?["regular"]?.GetValue<string>();
                if (string.IsNullOrEmpty(u))
                {
                    u = urls?["full"]?.GetValue<string>();
                }
                results.Add(new { id = p?["id"]?.GetValue<string>() ?? "", url = u ?? "", thumb = urls?["thumb"]?.GetValue<string>() ?? "" });
            }
            return Results.Ok(new { results });
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to search");
        }
    }

    /// <summary>API: quản trị viên tạo tài khoản người dùng.</summary>
    [HttpPost("api/instance/users/")]
    public async Task<IResult> CreateUser()
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        var ct = HttpContext.RequestAborted;
        var b = await Body<CreateUserRequest>(HttpContext);
        if (b is null || !InstanceAccountService.IsValidEmail(b.Email))
        {
            return BadReq("a valid email is required");
        }
        var role = (int)Roles.Member;
        if (b.Role is { } r)
        {
            if (r is not (Roles.Guest or Roles.Member or Roles.Admin))
            {
                return Err(400, "Invalid role");
            }
            role = r;
        }
        Workspace? w = null;
        var slug = b.WorkspaceSlug?.Trim() ?? "";
        if (slug != "")
        {
            w = await workspaceStore.GetBySlugAsync(slug, ct);
            if (w is null)
            {
                return Err(404, "Workspace not found");
            }
        }
        var password = InstanceAccountService.GeneratePassword();
        User user;
        try
        {
            user = await instanceAccountService.CreateUserAsync(b.Email!, b.FirstName?.Trim(), b.LastName?.Trim(), password, ct);
        }
        catch (EmailTakenException)
        {
            return Err(409, "Email already registered");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to create user");
        }
        if (w is not null)
        {
            try
            {
                await accountStore.AddWorkspaceMemberAsync(w.Id, user.Id, role, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return Results.Json(new Dictionary<string, object?> { ["error"] = "User created but adding to workspace failed", ["user_id"] = user.Id }, statusCode: 500);
            }
        }
        return Results.Json(new Dictionary<string, object?> { ["user"] = UserJson(user), ["password"] = password }, statusCode: 201);
    }

    /// <summary>API: quản trị viên đặt lại mật khẩu người dùng.</summary>
    [HttpPost("api/instance/users/{id}/reset-password/")]
    public async Task<IResult> ResetPassword([FromRoute] string id)
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        var ct = HttpContext.RequestAborted;
        if (!Guid.TryParse(id, out var gid))
        {
            return Err(400, "Invalid user id");
        }
        var user = await userStore.GetByIdAsync(gid, ct);
        if (user is null)
        {
            return Err(404, "User not found");
        }
        var password = InstanceAccountService.GeneratePassword();
        try
        {
            await instanceAccountService.ResetPasswordAsync(gid, password, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to reset password");
        }
        return Results.Ok(new Dictionary<string, object?> { ["user"] = UserJson(user), ["password"] = password });
    }

    /// <summary>API: liệt kê quản trị viên instance.</summary>
    [HttpGet("api/instance/admins/")]
    public async Task<IResult> ListAdmins()
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        return Results.Ok((await instanceAdminStore.ListAsync(HttpContext.RequestAborted)).Select(a => a.ToJson()));
    }

    /// <summary>API: thêm quản trị viên instance.</summary>
    [HttpPost("api/instance/admins/")]
    public async Task<IResult> AddAdmin()
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        var ct = HttpContext.RequestAborted;
        var b = await Body<AddAdminRequest>(HttpContext);
        if (b is null || !InstanceAccountService.IsValidEmail(b.Email))
        {
            return BadReq("a valid email is required");
        }
        var u = await userStore.GetByEmailAsync(b.Email!.Trim().ToLowerInvariant(), ct);
        if (u is null)
        {
            return Err(404, "No user with that email");
        }
        var existing = await instanceAdminStore.GetByUserIdAsync(u.Id, ct);
        if (existing is not null)
        {
            return Results.Ok(existing.ToJson());
        }
        var role = (int)Roles.Owner;
        if (b.Role is { } r)
        {
            if (r != Roles.Admin && r != Roles.Owner)
            {
                return Err(400, "Invalid role");
            }
            role = r;
        }
        try
        {
            return Results.Json((await instanceAdminStore.CreateAsync(u.Id, role, true, ct)).ToJson(), statusCode: 201);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to add instance admin");
        }
    }

    /// <summary>API: gỡ quản trị viên, không cho gỡ người cuối cùng.</summary>
    [HttpDelete("api/instance/admins/{id}/")]
    public async Task<IResult> RemoveAdmin([FromRoute] string id)
    {
        if (!await IsAdmin(HttpContext))
        {
            return NotAdmin;
        }
        if (!Guid.TryParse(id.Trim(), out var gid))
        {
            return Err(400, "Invalid admin id");
        }
        try
        {
            await instanceAdminStore.DeleteIfNotLastAsync(gid, HttpContext.RequestAborted);
        }
        catch (LastAdminException)
        {
            return Err(400, "Cannot remove the last instance admin");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to remove instance admin");
        }
        return Results.NoContent();
    }
}
