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
public sealed class UserAccountController(
    IUserStore userStore,
    InstanceAccountService instanceAccountService,
    IAccountStore accountStore,
    IInstanceSettings instanceSettings,
    IUserMailer userMailer,
    ILoggerFactory loggerFactory
) : InstanceControllerBase
{
    /// <summary>API: cập nhật hồ sơ người dùng hiện tại.</summary>
    [HttpPatch("api/users/me/")]
    public async Task<IResult> UpdateMe()
    {
        var ct = HttpContext.RequestAborted;
        var b = await Body<UpdateMeRequest>(HttpContext);
        if (b is null)
        {
            return BadReq("invalid JSON body");
        }
        if (Over(b.FirstName, 255) || Over(b.LastName, 255) || Over(b.DisplayName, 255) || Over(b.UserTimezone, 100) ||
            Over(b.Avatar, 2048) || Over(b.CoverImage, 2048))
        {
            return BadReq("a field exceeds its maximum length");
        }
        var u = await userStore.GetByIdAsync(HttpContext.Me().Id, ct);
        if (u is null)
        {
            return Err(401, "Authentication required");
        }
        if (b.FirstName is not null)
        {
            u.FirstName = b.FirstName;
        }
        if (b.LastName is not null)
        {
            u.LastName = b.LastName;
        }
        if (b.DisplayName is not null)
        {
            u.DisplayName = b.DisplayName;
        }
        if (b.UserTimezone is not null)
        {
            u.UserTimezone = b.UserTimezone == "" ? "UTC" : b.UserTimezone;
        }
        if (b.Avatar is not null)
        {
            u.Avatar = b.Avatar;
        }
        if (b.CoverImage is not null)
        {
            u.CoverImage = b.CoverImage;
        }
        try
        {
            await instanceAccountService.UpdateProfileAsync(u, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Update failed");
        }
        return Results.Ok(UserJson((await userStore.GetByIdAsync(u.Id, ct))!));
    }

    /// <summary>API: đổi mật khẩu.</summary>
    [HttpPost("api/users/me/change-password/")]
    public async Task<IResult> ChangePassword()
    {
        var b = await Body<ChangePasswordRequest>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.CurrentPassword) || (b.NewPassword?.Length ?? 0) < 8)
        {
            return BadReq("current_password and new_password (min 8) are required");
        }
        try
        {
            if (!await instanceAccountService.ChangePasswordAsync(HttpContext.Me().Id, b.CurrentPassword, b.NewPassword!, SessionAuth.SessionKey(HttpContext), HttpContext.RequestAborted))
            {
                return Err(400, "Current password is incorrect");
            }
        }
        catch (PasswordTooWeakException)
        {
            return Err(400, InstanceAccountService.WeakMessage);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to change password");
        }
        return Results.NoContent();
    }

    /// <summary>API: đặt mật khẩu lần đầu.</summary>
    [HttpPost("api/users/me/set-password/")]
    public async Task<IResult> SetPassword()
    {
        var b = await Body<SetPasswordRequest>(HttpContext);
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

    /// <summary>API: lấy tuỳ chọn thông báo.</summary>
    [HttpGet("api/users/me/notification-preferences/")]
    public async Task<IResult> GetNotificationPreferences()
    {
        try
        {
            return Results.Ok((await accountStore.GetGlobalPrefAsync(HttpContext.Me().Id, HttpContext.RequestAborted) ?? new NotificationPreference()).ToJson());
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to load preferences");
        }
    }

    /// <summary>API: cập nhật tuỳ chọn thông báo.</summary>
    [HttpPut("api/users/me/notification-preferences/")]
    public async Task<IResult> UpdateNotificationPreferences()
    {
        var ct = HttpContext.RequestAborted;
        JsonObject? body;
        try
        {
            body = await Request.ReadFromJsonAsync<JsonObject>(ct);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            body = null;
        }
        if (body is null)
        {
            return BadReq("invalid JSON body");
        }
        try
        {
            var p = await accountStore.GetGlobalPrefAsync(HttpContext.Me().Id, ct) ?? new NotificationPreference();
            bool? B(string k)
            {
                if (body[k] is not JsonValue v)
                {
                    return null;
                }
                return v.TryGetValue<bool>(out var x) ? x : null;
            }
            if (B("property_change") is { } a)
            {
                p.PropertyChange = a;
            }
            if (B("state_change") is { } b2)
            {
                p.StateChange = b2;
            }
            if (B("comment") is { } c2)
            {
                p.CommentEnabled = c2;
            }
            if (B("mention") is { } d)
            {
                p.Mention = d;
            }
            if (B("issue_completed") is { } e)
            {
                p.IssueCompleted = e;
            }
            if (B("email_property_change") is { } f)
            {
                p.EmailPropertyChange = f;
            }
            if (B("email_state_change") is { } g)
            {
                p.EmailStateChange = g;
            }
            if (B("email_comment") is { } h)
            {
                p.EmailComment = h;
            }
            if (B("email_mention") is { } i)
            {
                p.EmailMention = i;
            }
            if (B("email_issue_completed") is { } j)
            {
                p.EmailIssueCompleted = j;
            }
            await accountStore.UpsertGlobalPrefAsync(HttpContext.Me().Id, p, ct);
            return Results.Ok(p.ToJson());
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to save preferences");
        }
    }

    /// <summary>API: vô hiệu hoá tài khoản hiện tại.</summary>
    [HttpPost("api/users/me/deactivate/")]
    public async Task<IResult> Deactivate()
    {
        try
        {
            await instanceAccountService.DeactivateAsync(HttpContext.Me().Id, HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Err(500, "Failed to deactivate account");
        }
        Response.Cookies.Delete(SessionAuth.CookieName, CookieOpts(HttpContext, null));
        return Results.NoContent();
    }

    /// <summary>API: yêu cầu đổi email.</summary>
    [HttpPost("api/users/me/change-email/")]
    public async Task<IResult> RequestEmailChange()
    {
        var ct = HttpContext.RequestAborted;
        var b = await Body<ChangeEmailRequest>(HttpContext);
        if (b is null || !InstanceAccountService.IsValidEmail(b.NewEmail))
        {
            return BadReq("a valid new_email is required");
        }
        if (!await instanceSettings.IsSmtpConfiguredAsync(ct))
        {
            return Err(503, "Outbound email is not configured. Set SMTP (host) in Instance admin → Email.");
        }
        string code;
        try
        {
            code = await instanceAccountService.RequestEmailChangeAsync(HttpContext.Me().Id, b.NewEmail!, ct);
        }
        catch (EmailChangeException e)
        {
            return Err(409, e.Message);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            loggerFactory.CreateLogger("Instance").LogError(e, "request email change");
            return Err(500, "Failed to start email change");
        }
        try
        {
            await userMailer.SendEmailChangeCodeAsync(b.NewEmail!.Trim().ToLowerInvariant(), code, HttpContext.Me().Id, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            loggerFactory.CreateLogger("Instance").LogError(e, "email change send");
            return Err(500, "Failed to send code");
        }
        return Results.Ok(new { message = "A confirmation code has been sent to the new address." });
    }

    /// <summary>API: xác nhận đổi email bằng mã.</summary>
    [HttpPost("api/users/me/change-email/verify/")]
    public async Task<IResult> VerifyEmailChange()
    {
        var b = await Body<VerifyEmailRequest>(HttpContext);
        if (b is null || string.IsNullOrEmpty(b.Code))
        {
            return BadReq("code is required");
        }
        try
        {
            return Results.Ok(new { email = await instanceAccountService.ConfirmEmailChangeAsync(HttpContext.Me().Id, b.Code, HttpContext.RequestAborted) });
        }
        catch (EmailChangeException e)
        {
            return e.Conflict ? Err(409, e.Message) : Err(400, "Invalid or expired code");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            loggerFactory.CreateLogger("Instance").LogError(e, "verify email change");
            return Err(500, "Failed to change email");
        }
    }

    /// <summary>API: lấy hoạt động gần đây của người dùng.</summary>
    [HttpGet("api/users/me/activity/")]
    public async Task<IResult> GetActivity()
    {
        var ct = HttpContext.RequestAborted;
        var usr = HttpContext.Me().Id.ToString();
        var comments = await accountStore.ListRecentCommentRowsAsync(usr, ct);
        var acts = await accountStore.ListRecentActivityRowsAsync(usr, ct);

        var issueIds = comments.Select(r => S(r, "issue_id")).Concat(acts.Select(r => S(r, "issue_id")))
            .Where(s => !string.IsNullOrEmpty(s)).Distinct().Cast<string>().ToList();
        var names = new Dictionary<string, string>();
        if (issueIds.Count > 0)
        {
            var issues = await accountStore.ListIssueNameRowsAsync(issueIds, ct);
            foreach (var r in issues)
            {
                names[S(r, "id") ?? ""] = S(r, "name") ?? "";
            }
        }

        var items = new List<(DateTime At, Dictionary<string, object?> Body)>();
        foreach (var r in comments)
        {
            var text = S(r, "comment", "comment_text", "comment_body", "comment_html", "comment_content", "body")
                       ?? r.Where(kv => kv.Key.StartsWith("comment", StringComparison.OrdinalIgnoreCase) && kv.Key.Length > 7 && kv.Value is string).Select(kv => (string)kv.Value!).FirstOrDefault();
            var desc = "Commented";
            if (!string.IsNullOrEmpty(text))
            {
                var snip = text.Trim();
                if (snip.Length > 200)
                {
                    snip = snip[..200] + "...";
                }
                desc = snip;
            }
            var at = r.TryGetValue("created_at", out var ca) && ca is DateTime dt ? dt : DateTime.MinValue;
            var iid = S(r, "issue_id") ?? "";
            items.Add((at, new Dictionary<string, object?>
            {
                ["id"] = S(r, "id"),
                ["type"] = "comment",
                ["created_at"] = at,
                ["description"] = desc,
                ["issue_id"] = iid,
                ["issue_name"] = names.GetValueOrDefault(iid, ""),
                ["workspace_id"] = S(r, "workspace_id"),
                ["project_id"] = S(r, "project_id"),
            }));
        }
        foreach (var r in acts)
        {
            var field = S(r, "field");
            if (field is "comment_added" or "comment_updated" or "comment_removed")
            {
                continue;
            }
            var at = r.TryGetValue("created_at", out var ca) && ca is DateTime dt ? dt : DateTime.MinValue;
            var iid = S(r, "issue_id") ?? "";
            items.Add((at, new Dictionary<string, object?>
            {
                ["id"] = S(r, "id"),
                ["type"] = "issue_activity",
                ["created_at"] = at,
                ["description"] = ActivityDescription(r, field),
                ["issue_id"] = iid,
                ["issue_name"] = names.GetValueOrDefault(iid, ""),
                ["workspace_id"] = S(r, "workspace_id"),
                ["project_id"] = S(r, "project_id"),
            }));
        }
        var outList = items.OrderByDescending(i => i.At).Take(50).Select(i => i.Body).ToList();
        return Results.Ok(new { activities = outList });
    }
}
