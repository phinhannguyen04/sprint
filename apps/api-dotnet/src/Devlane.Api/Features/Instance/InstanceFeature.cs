using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Auth;
using Devlane.Api.Config;
using Devlane.Api.Models;
using Devlane.Api.Stores;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MimeKit;
using static Devlane.Api.Http.Api;

namespace Devlane.Api.Features.Instance;

public sealed record SetupRequest(string? FirstName, string? LastName, string? Email, string? Password, string? CompanyName);
public sealed record AddAdminRequest(string? Email, int? Role);
public sealed record CreateUserRequest(string? Email, string? FirstName, string? LastName, string? WorkspaceSlug, int? Role);
public sealed record UpdateMeRequest(string? FirstName, string? LastName, string? DisplayName, string? UserTimezone, string? Avatar, string? CoverImage);
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
public sealed record SetPasswordRequest(string? Password);
public sealed record ChangeEmailRequest(string? NewEmail);
public sealed record VerifyEmailRequest(string? Code);
public sealed record TestEmailRequest(string? Host, string? Port, string? SenderEmail, string? Security, string? Username, string? Password);

/// <summary>Instance settings/admins/setup, admin-provisioned users, auth config and the /users/me/* account endpoints.</summary>
public sealed class InstanceFeature : IFeature
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public void Register(IServiceCollection services, AppConfig cfg)
    {
        services.AddSingleton<InstanceSettingStore>();
        services.AddSingleton<InstanceAdminStore>();
        services.AddSingleton<AccountStore>();
        services.AddSingleton<InstanceSettingsService>();
        services.AddSingleton<IInstanceSettings>(sp => sp.GetRequiredService<InstanceSettingsService>());
        services.AddSingleton<InstanceAccountService>();
        services.TryAddSingleton<IUserMailer, NoopUserMailer>();
    }

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        // ---- unauthenticated ----
        root.MapPost("/api/instance/setup/", Setup).AllowAnonymous();
        root.MapGet("/auth/config/", AuthConfig).AllowAnonymous();
        root.MapPost("/auth/set-password/", SetPassword).RequireAuthorization();

        // ---- instance admin ----
        api.MapGet("/instance/settings/", GetSettings);
        api.MapPatch("/instance/settings/{key}", UpdateSetting);
        api.MapPost("/instance/settings/email/test", SendTestEmail);
        api.MapGet("/instance/unsplash/search", UnsplashSearch);
        api.MapPost("/instance/users/", CreateUser);
        api.MapPost("/instance/users/{id}/reset-password/", ResetUserPassword);
        api.MapGet("/instance/admins/", ListAdmins);
        api.MapPost("/instance/admins/", AddAdmin);
        api.MapDelete("/instance/admins/{id}/", RemoveAdmin);

        // ---- /users/me/* (GET /users/me/ lives in Endpoints.cs) ----
        api.MapPatch("/users/me/", UpdateMe);
        api.MapPost("/users/me/change-password/", ChangePassword);
        api.MapPost("/users/me/set-password/", SetPassword);
        api.MapGet("/users/me/notification-preferences/", GetNotifPrefs);
        api.MapPut("/users/me/notification-preferences/", UpdateNotifPrefs);
        api.MapPost("/users/me/deactivate/", Deactivate);
        api.MapPost("/users/me/change-email/", RequestEmailChange);
        api.MapPost("/users/me/change-email/verify/", VerifyEmailChange);
        api.MapGet("/users/me/activity/", Activity);
    }

    // ------------------------------------------------------------------ helpers
    private static async Task<T?> Body<T>(HttpContext c) where T : class
    {
        try { return await c.Request.ReadFromJsonAsync<T>(c.RequestAborted); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException) { return null; }
    }

    private static IResult BadReq(string detail = "") =>
        Results.Json(new Dictionary<string, object?> { ["error"] = "Invalid request", ["detail"] = detail }, statusCode: 400);

    private static async Task<bool> IsAdmin(HttpContext c) =>
        await c.RequestServices.GetRequiredService<IInstanceSettings>().IsAdminAsync(c.Me().Id, c.RequestAborted);

    private static readonly IResult NotAdmin = Err(403, "Instance admin access required");

    private static CookieOptions CookieOpts(HttpContext c, TimeSpan? maxAge) => new()
    {
        Path = "/", HttpOnly = true, SameSite = SameSiteMode.Lax, MaxAge = maxAge,
        Secure = c.Request.IsHttps || string.Equals(c.Request.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase),
    };

    /// <summary>Go userResponse (strings default to "").</summary>
    private static object UserJson(User u) => new Dictionary<string, object?>
    {
        ["id"] = u.Id.ToString(), ["email"] = u.Email, ["username"] = u.Username, ["first_name"] = u.FirstName ?? "",
        ["last_name"] = u.LastName ?? "", ["display_name"] = u.DisplayName ?? "", ["avatar"] = u.Avatar ?? "",
        ["cover_image"] = u.CoverImage ?? "", ["is_active"] = u.IsActive, ["is_onboarded"] = u.IsOnboarded,
        ["is_password_autoset"] = u.IsPasswordAutoset, ["date_joined"] = u.DateJoined, ["created_at"] = u.CreatedAt,
        ["updated_at"] = u.UpdatedAt, ["user_timezone"] = u.UserTimezone,
    };

    // ------------------------------------------------------------------ setup / auth config
    private static async Task<IResult> Setup(HttpContext c, UserStore users, InstanceAccountService acct, InstanceAdminStore admins,
        InstanceSettingStore settings)
    {
        var ct = c.RequestAborted;
        if (await users.CountAsync(ct) > 0) return Err(403, "Instance is already set up");
        var b = await Body<SetupRequest>(c);
        if (b is null || string.IsNullOrWhiteSpace(b.FirstName) || string.IsNullOrWhiteSpace(b.LastName) ||
            !InstanceAccountService.IsValidEmail(b.Email) || (b.Password?.Length ?? 0) < 8)
            return BadReq("first_name, last_name, a valid email and a password of at least 8 characters are required");
        User user;
        try { user = await acct.CreateUserAsync(b.Email!, b.FirstName, b.LastName, b.Password!, ct); }
        catch (PasswordTooWeakException) { return Err(400, InstanceAccountService.WeakMessage); }
        catch (EmailTakenException) { return Err(409, "Email already registered"); }
        var sessionKey = await acct.StartSessionAsync(user.Id, ct);

        await admins.CreateAsync(user.Id, Roles.Owner, true, ct);
        var name = b.CompanyName?.Trim() ?? "";
        if (name == "") name = user.DisplayName ?? "";
        await settings.UpsertAsync("general", new JsonObject
        {
            ["instance_id"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(12)).ToLowerInvariant(),
            ["admin_email"] = b.Email, ["instance_name"] = name, ["only_admin_can_create_workspace"] = false,
        }, ct);

        c.Response.Cookies.Append(SessionAuth.CookieName, sessionKey, CookieOpts(c, TimeSpan.FromDays(SessionStore.ExpireDays)));
        return Results.Json(UserJson(user), statusCode: 201);
    }

    private static async Task<IResult> AuthConfig(HttpContext c, IInstanceSettings settings, AppConfig cfg)
    {
        var ct = c.RequestAborted;
        var baseUrl = cfg.ApiPublicUrl.Trim().TrimEnd('/');
        if (baseUrl == "")
        {
            var scheme = c.Request.IsHttps || string.Equals(c.Request.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase) ? "https" : "http";
            baseUrl = $"{scheme}://{c.Request.Host}";
        }
        var o = new Dictionary<string, object?>
        {
            ["is_email_password_enabled"] = true, ["is_magic_code_enabled"] = false, ["enable_signup"] = false,
            ["is_smtp_configured"] = await settings.IsSmtpConfiguredAsync(ct),
            ["is_google_enabled"] = false, ["is_github_enabled"] = false, ["is_gitlab_enabled"] = false,
            ["is_workspace_creation_disabled"] = await settings.OnlyAdminCanCreateWorkspaceAsync(ct),
            ["oauth_redirect_base"] = baseUrl,
        };
        var js = (Environment.GetEnvironmentVariable("FRONTEND_PUBLIC_URL") ?? "").Trim();
        if (js == "") js = cfg.AppBaseUrl.Trim();
        js = js.TrimEnd('/');
        if (js != "") o["oauth_js_origin"] = js;
        return Results.Ok(o);
    }

    // ------------------------------------------------------------------ settings
    private static async Task<IResult> GetSettings(HttpContext c, InstanceSettingsService s)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        try { return Results.Ok(await s.GetAllDecryptedAsync(c.RequestAborted)); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to load settings"); }
    }

    private static async Task<IResult> UpdateSetting(string key, HttpContext c, InstanceSettingsService s)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        key = key.Trim().ToLowerInvariant();
        if (key == "" || !InstanceSettingsService.SectionKeys.Contains(key)) return Err(400, "Invalid settings key");
        JsonObject? req;
        try { req = (await c.Request.ReadFromJsonAsync<JsonObject>(c.RequestAborted))?["value"] as JsonObject; }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException) { req = null; }
        if (req is null) return BadReq("value is required");
        try
        {
            var saved = await s.UpdateAsync(key, req, c.RequestAborted);
            return Results.Ok(new Dictionary<string, object?> { ["key"] = key, ["value"] = saved });
        }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to save settings"); }
    }

    private static async Task<IResult> SendTestEmail(HttpContext c, ILoggerFactory lf)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        var b = await Body<TestEmailRequest>(c);
        if (b is null || string.IsNullOrEmpty(b.Host) || string.IsNullOrEmpty(b.Port) || !InstanceAccountService.IsValidEmail(b.SenderEmail) || string.IsNullOrEmpty(b.Security))
            return Results.Json(new Dictionary<string, object?> { ["error"] = "Invalid email settings", ["detail"] = "host, port, sender_email, security are required" }, statusCode: 400);
        var host = b.Host.Trim();
        if (host == "") return Err(400, "SMTP host is required");
        if (!int.TryParse(b.Port.Trim(), out var port) || port < 1 || port > 65535) return Err(400, "SMTP port must be between 1 and 65535");
        var security = b.Security.Trim();
        if (security is not ("TLS" or "SSL" or "None")) return Err(400, "Invalid email security setting");
        var me = c.Me();
        if (me.Email is null || me.Email.Trim() == "") return Err(400, "Your account does not have an email address");
        var recipient = me.Email.Trim();
        var sender = b.SenderEmail!.Trim();
        try
        {
            var msg = new MimeMessage();
            msg.From.Add(MailboxAddress.Parse(sender));
            msg.To.Add(MailboxAddress.Parse(recipient));
            msg.Subject = "Devlane SMTP test email";
            msg.Body = new TextPart("plain") { Text = "This is a test email from Devlane. Your SMTP settings are working." };
            using var smtp = new SmtpClient { Timeout = 15000 };
            var opt = security switch { "SSL" => SecureSocketOptions.SslOnConnect, "TLS" => SecureSocketOptions.StartTls, _ => SecureSocketOptions.None };
            await smtp.ConnectAsync(host, port, opt, c.RequestAborted);
            if (!string.IsNullOrWhiteSpace(b.Username)) await smtp.AuthenticateAsync(b.Username.Trim(), b.Password ?? "", c.RequestAborted);
            await smtp.SendAsync(new MailKit.SendRequest(msg), c.RequestAborted);
            await smtp.DisconnectAsync(true, c.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            lf.CreateLogger("Instance").LogError(e, "send SMTP test email to {Recipient}", recipient);
            return Err(502, "Failed to send test email. Check the SMTP settings and server logs.");
        }
        return Results.Ok(new { message = "Test email sent" });
    }

    private static async Task<IResult> UnsplashSearch(string? q, HttpContext c, IInstanceSettings settings)
    {
        var ct = c.RequestAborted;
        var row = await settings.GetAsync("image", ct);
        if (row is null) return Err(400, "Unsplash is not configured");
        var dec = InstanceSettingsService.DecryptSecrets("image", row);
        var keyVal = (dec["unsplash_access_key"] as JsonValue)?.TryGetValue<string>(out var k) == true ? k!.Trim() : "";
        if (keyVal == "") return Err(400, "Unsplash is not configured");
        q = (q ?? "").Trim();
        if (q == "") return Results.Ok(new { results = Array.Empty<object>() });
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.unsplash.com/search/photos?query=" + Uri.EscapeDataString(q) + "&per_page=20");
            req.Headers.TryAddWithoutValidation("Authorization", "Client-ID " + keyVal);
            using var resp = await Http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return Err(502, "Unsplash search failed");
            var doc = await resp.Content.ReadFromJsonAsync<JsonObject>(ct);
            var results = new List<object>();
            foreach (var p in doc?["results"] as JsonArray ?? [])
            {
                var urls = p?["urls"];
                var u = urls?["regular"]?.GetValue<string>();
                if (string.IsNullOrEmpty(u)) u = urls?["full"]?.GetValue<string>();
                results.Add(new { id = p?["id"]?.GetValue<string>() ?? "", url = u ?? "", thumb = urls?["thumb"]?.GetValue<string>() ?? "" });
            }
            return Results.Ok(new { results });
        }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to search"); }
    }

    // ------------------------------------------------------------------ admins
    private static async Task<IResult> ListAdmins(HttpContext c, InstanceAdminStore admins)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        return Results.Ok((await admins.ListAsync(c.RequestAborted)).Select(a => a.ToJson()));
    }

    private static async Task<IResult> AddAdmin(HttpContext c, InstanceAdminStore admins, UserStore users)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        var ct = c.RequestAborted;
        var b = await Body<AddAdminRequest>(c);
        if (b is null || !InstanceAccountService.IsValidEmail(b.Email)) return BadReq("a valid email is required");
        var u = await users.GetByEmailAsync(b.Email!.Trim().ToLowerInvariant(), ct);
        if (u is null) return Err(404, "No user with that email");
        var existing = await admins.GetByUserIdAsync(u.Id, ct);
        if (existing is not null) return Results.Ok(existing.ToJson());
        var role = (int)Roles.Owner;
        if (b.Role is { } r)
        {
            if (r != Roles.Admin && r != Roles.Owner) return Err(400, "Invalid role");
            role = r;
        }
        try { return Results.Json((await admins.CreateAsync(u.Id, role, true, ct)).ToJson(), statusCode: 201); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to add instance admin"); }
    }

    private static async Task<IResult> RemoveAdmin(string id, HttpContext c, InstanceAdminStore admins)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        if (!Guid.TryParse(id.Trim(), out var gid)) return Err(400, "Invalid admin id");
        try { await admins.DeleteIfNotLastAsync(gid, c.RequestAborted); }
        catch (LastAdminException) { return Err(400, "Cannot remove the last instance admin"); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to remove instance admin"); }
        return Results.NoContent();
    }

    // ------------------------------------------------------------------ admin-provisioned users
    private static async Task<IResult> CreateUser(HttpContext c, InstanceAccountService acct, WorkspaceStore ws, AccountStore accounts)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        var ct = c.RequestAborted;
        var b = await Body<CreateUserRequest>(c);
        if (b is null || !InstanceAccountService.IsValidEmail(b.Email)) return BadReq("a valid email is required");
        var role = (int)Roles.Member;
        if (b.Role is { } r)
        {
            if (r is not (Roles.Guest or Roles.Member or Roles.Admin)) return Err(400, "Invalid role");
            role = r;
        }
        Workspace? w = null;
        var slug = b.WorkspaceSlug?.Trim() ?? "";
        if (slug != "")
        {
            w = await ws.GetBySlugAsync(slug, ct);
            if (w is null) return Err(404, "Workspace not found");
        }
        var password = InstanceAccountService.GeneratePassword();
        User user;
        try { user = await acct.CreateUserAsync(b.Email!, b.FirstName?.Trim(), b.LastName?.Trim(), password, ct); }
        catch (EmailTakenException) { return Err(409, "Email already registered"); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to create user"); }
        if (w is not null)
        {
            try { await accounts.AddWorkspaceMemberAsync(w.Id, user.Id, role, ct); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return Results.Json(new Dictionary<string, object?> { ["error"] = "User created but adding to workspace failed", ["user_id"] = user.Id }, statusCode: 500);
            }
        }
        return Results.Json(new Dictionary<string, object?> { ["user"] = UserJson(user), ["password"] = password }, statusCode: 201);
    }

    private static async Task<IResult> ResetUserPassword(string id, HttpContext c, UserStore users, InstanceAccountService acct)
    {
        if (!await IsAdmin(c)) return NotAdmin;
        var ct = c.RequestAborted;
        if (!Guid.TryParse(id, out var gid)) return Err(400, "Invalid user id");
        var user = await users.GetByIdAsync(gid, ct);
        if (user is null) return Err(404, "User not found");
        var password = InstanceAccountService.GeneratePassword();
        try { await acct.ResetPasswordAsync(gid, password, ct); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to reset password"); }
        return Results.Ok(new Dictionary<string, object?> { ["user"] = UserJson(user), ["password"] = password });
    }

    // ------------------------------------------------------------------ /users/me/*
    private static async Task<IResult> UpdateMe(HttpContext c, UserStore users, InstanceAccountService acct)
    {
        var ct = c.RequestAborted;
        var b = await Body<UpdateMeRequest>(c);
        if (b is null) return BadReq("invalid JSON body");
        if (Over(b.FirstName, 255) || Over(b.LastName, 255) || Over(b.DisplayName, 255) || Over(b.UserTimezone, 100) ||
            Over(b.Avatar, 2048) || Over(b.CoverImage, 2048))
            return BadReq("a field exceeds its maximum length");
        var u = await users.GetByIdAsync(c.Me().Id, ct);
        if (u is null) return Err(401, "Authentication required");
        if (b.FirstName is not null) u.FirstName = b.FirstName;
        if (b.LastName is not null) u.LastName = b.LastName;
        if (b.DisplayName is not null) u.DisplayName = b.DisplayName;
        if (b.UserTimezone is not null) u.UserTimezone = b.UserTimezone == "" ? "UTC" : b.UserTimezone;
        if (b.Avatar is not null) u.Avatar = b.Avatar;
        if (b.CoverImage is not null) u.CoverImage = b.CoverImage;
        try { await acct.UpdateProfileAsync(u, ct); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Update failed"); }
        return Results.Ok(UserJson((await users.GetByIdAsync(u.Id, ct))!));
    }

    private static bool Over(string? s, int max) => s is not null && s.EnumerateRunes().Count() > max;

    private static async Task<IResult> ChangePassword(HttpContext c, InstanceAccountService acct)
    {
        var b = await Body<ChangePasswordRequest>(c);
        if (b is null || string.IsNullOrEmpty(b.CurrentPassword) || (b.NewPassword?.Length ?? 0) < 8) return BadReq("current_password and new_password (min 8) are required");
        try
        {
            if (!await acct.ChangePasswordAsync(c.Me().Id, b.CurrentPassword, b.NewPassword!, SessionAuth.SessionKey(c), c.RequestAborted))
                return Err(400, "Current password is incorrect");
        }
        catch (PasswordTooWeakException) { return Err(400, InstanceAccountService.WeakMessage); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to change password"); }
        return Results.NoContent();
    }

    private static async Task<IResult> SetPassword(HttpContext c, InstanceAccountService acct, UserStore users)
    {
        var b = await Body<SetPasswordRequest>(c);
        if (b is null || (b.Password?.Length ?? 0) < 8) return BadReq("password (min 8) is required");
        var me = c.Me();
        try { await acct.SetPasswordAsync(me.Id, b.Password!, SessionAuth.SessionKey(c), c.RequestAborted); }
        catch (PasswordTooWeakException) { return Err(400, InstanceAccountService.WeakMessage); }
        catch (PasswordAlreadySetException) { return Err(400, "Password is already set. Use change-password instead."); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to set password"); }
        me.IsPasswordAutoset = false;
        return Results.Ok(UserJson(me));
    }

    private static async Task<IResult> GetNotifPrefs(HttpContext c, AccountStore accounts)
    {
        try { return Results.Ok((await accounts.GetGlobalPrefAsync(c.Me().Id, c.RequestAborted) ?? new NotificationPreference()).ToJson()); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to load preferences"); }
    }

    private static async Task<IResult> UpdateNotifPrefs(HttpContext c, AccountStore accounts)
    {
        var ct = c.RequestAborted;
        JsonObject? body;
        try { body = await c.Request.ReadFromJsonAsync<JsonObject>(ct); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException) { body = null; }
        if (body is null) return BadReq("invalid JSON body");
        try
        {
            var p = await accounts.GetGlobalPrefAsync(c.Me().Id, ct) ?? new NotificationPreference();
            bool? B(string k)
            {
                if (body[k] is not JsonValue v) return null;
                return v.TryGetValue<bool>(out var x) ? x : null;
            }
            if (B("property_change") is { } a) p.PropertyChange = a;
            if (B("state_change") is { } b2) p.StateChange = b2;
            if (B("comment") is { } c2) p.CommentEnabled = c2;
            if (B("mention") is { } d) p.Mention = d;
            if (B("issue_completed") is { } e) p.IssueCompleted = e;
            if (B("email_property_change") is { } f) p.EmailPropertyChange = f;
            if (B("email_state_change") is { } g) p.EmailStateChange = g;
            if (B("email_comment") is { } h) p.EmailComment = h;
            if (B("email_mention") is { } i) p.EmailMention = i;
            if (B("email_issue_completed") is { } j) p.EmailIssueCompleted = j;
            await accounts.UpsertGlobalPrefAsync(c.Me().Id, p, ct);
            return Results.Ok(p.ToJson());
        }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to save preferences"); }
    }

    private static async Task<IResult> Deactivate(HttpContext c, InstanceAccountService acct)
    {
        try { await acct.DeactivateAsync(c.Me().Id, c.RequestAborted); }
        catch (Exception e) when (e is not OperationCanceledException) { return Err(500, "Failed to deactivate account"); }
        c.Response.Cookies.Delete(SessionAuth.CookieName, CookieOpts(c, null));
        return Results.NoContent();
    }

    private static async Task<IResult> RequestEmailChange(HttpContext c, InstanceAccountService acct, IInstanceSettings settings, IUserMailer mailer, ILoggerFactory lf)
    {
        var ct = c.RequestAborted;
        var b = await Body<ChangeEmailRequest>(c);
        if (b is null || !InstanceAccountService.IsValidEmail(b.NewEmail)) return BadReq("a valid new_email is required");
        if (!await settings.IsSmtpConfiguredAsync(ct))
            return Err(503, "Outbound email is not configured. Set SMTP (host) in Instance admin → Email.");
        string code;
        try { code = await acct.RequestEmailChangeAsync(c.Me().Id, b.NewEmail!, ct); }
        catch (EmailChangeException e) { return Err(409, e.Message); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            lf.CreateLogger("Instance").LogError(e, "request email change");
            return Err(500, "Failed to start email change");
        }
        try { await mailer.SendEmailChangeCodeAsync(b.NewEmail!.Trim().ToLowerInvariant(), code, c.Me().Id, ct); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            lf.CreateLogger("Instance").LogError(e, "email change send");
            return Err(500, "Failed to send code");
        }
        return Results.Ok(new { message = "A confirmation code has been sent to the new address." });
    }

    private static async Task<IResult> VerifyEmailChange(HttpContext c, InstanceAccountService acct, ILoggerFactory lf)
    {
        var b = await Body<VerifyEmailRequest>(c);
        if (b is null || string.IsNullOrEmpty(b.Code)) return BadReq("code is required");
        try { return Results.Ok(new { email = await acct.ConfirmEmailChangeAsync(c.Me().Id, b.Code, c.RequestAborted) }); }
        catch (EmailChangeException e) { return e.Conflict ? Err(409, e.Message) : Err(400, "Invalid or expired code"); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            lf.CreateLogger("Instance").LogError(e, "verify email change");
            return Err(500, "Failed to change email");
        }
    }

    // ------------------------------------------------------------------ activity feed
    private static string? S(IDictionary<string, object?> r, params string[] names)
    {
        foreach (var n in names)
            if (r.TryGetValue(n, out var v) && v is not null and not DBNull) return v.ToString();
        return null;
    }

    private static async Task<IResult> Activity(HttpContext c, AccountStore accounts)
    {
        var ct = c.RequestAborted;
        var usr = c.Me().Id.ToString();
        var comments = await accounts.TryQueryAsync(
            "SELECT * FROM issue_comments WHERE created_by_id = :usr AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST 50 ROWS ONLY", new { usr }, ct);
        var acts = await accounts.TryQueryAsync(
            "SELECT * FROM issue_activities WHERE actor_id = :usr AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST 50 ROWS ONLY", new { usr }, ct);

        var issueIds = comments.Select(r => S(r, "issue_id")).Concat(acts.Select(r => S(r, "issue_id")))
            .Where(s => !string.IsNullOrEmpty(s)).Distinct().Cast<string>().ToList();
        var names = new Dictionary<string, string>();
        if (issueIds.Count > 0)
        {
            var issues = await accounts.TryQueryAsync("SELECT id, name FROM issues WHERE id IN :ids", new { ids = issueIds }, ct);
            foreach (var r in issues) names[S(r, "id") ?? ""] = S(r, "name") ?? "";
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
                if (snip.Length > 200) snip = snip[..200] + "...";
                desc = snip;
            }
            var at = r.TryGetValue("created_at", out var ca) && ca is DateTime dt ? dt : DateTime.MinValue;
            var iid = S(r, "issue_id") ?? "";
            items.Add((at, new Dictionary<string, object?>
            {
                ["id"] = S(r, "id"), ["type"] = "comment", ["created_at"] = at, ["description"] = desc, ["issue_id"] = iid,
                ["issue_name"] = names.GetValueOrDefault(iid, ""), ["workspace_id"] = S(r, "workspace_id"), ["project_id"] = S(r, "project_id"),
            }));
        }
        foreach (var r in acts)
        {
            var field = S(r, "field");
            if (field is "comment_added" or "comment_updated" or "comment_removed") continue;
            var at = r.TryGetValue("created_at", out var ca) && ca is DateTime dt ? dt : DateTime.MinValue;
            var iid = S(r, "issue_id") ?? "";
            items.Add((at, new Dictionary<string, object?>
            {
                ["id"] = S(r, "id"), ["type"] = "issue_activity", ["created_at"] = at,
                ["description"] = ActivityDescription(r, field), ["issue_id"] = iid,
                ["issue_name"] = names.GetValueOrDefault(iid, ""), ["workspace_id"] = S(r, "workspace_id"), ["project_id"] = S(r, "project_id"),
            }));
        }
        var outList = items.OrderByDescending(i => i.At).Take(50).Select(i => i.Body).ToList();
        return Results.Ok(new { activities = outList });
    }

    private static string ActivityDescription(IDictionary<string, object?> r, string? field)
    {
        var comment = S(r, "comment", "comment_text");
        if (!string.IsNullOrWhiteSpace(comment)) return comment.Trim();
        var verb = S(r, "verb") ?? "";
        if (verb == "created") return "Created issue";
        if (verb == "deleted") return "Deleted issue";
        if (string.IsNullOrEmpty(field)) { verb = verb.Trim(); return verb == "" ? verb : char.ToUpperInvariant(verb[0]) + verb[1..]; }
        var f = field.Replace('_', ' ');
        var oldV = S(r, "old_value");
        var newV = S(r, "new_value");
        if (oldV is not null && newV is not null) return $"Updated {f} from {oldV} to {newV}";
        if (newV is not null) return $"Updated {f} to {newV}";
        if (oldV is not null) return $"Updated {f} from {oldV}";
        return $"Updated {f}";
    }
}
