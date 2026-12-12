using System.Globalization;
using Devlane.Api.Auth;
using Devlane.Api.Config;
using Devlane.Api.Http;
using Devlane.Api.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Devlane.Api.Features.WorkspaceExtras;

/// <summary>API tokens, workspace member routes, invitations and webhook CRUD.</summary>
public sealed class WorkspaceExtrasFeature : IFeature
{
    public void Register(IServiceCollection s, AppConfig cfg)
    {
        s.AddSingleton<ApiTokenStore>();
        s.AddSingleton<MemberInviteStore>();
        s.AddSingleton<WebhookStore>();
        s.AddSingleton<ApiTokenService>();
        s.AddSingleton<MemberInviteService>();
        s.AddSingleton<WebhookService>();
        s.TryAddSingleton<IInviteMailer, NoopInviteMailer>();
    }

    public sealed record TokenBody(string? Label, string? Description, string? ExpiresIn, string? ExpiredAt);
    public sealed record RoleBody(short? Role);
    public sealed record InviteBody(string? Email, short? Role);
    public sealed record JoinBody(string? Token);
    public sealed record HookBody(string? Url, bool? IsActive, bool? Project, bool? Issue, bool? Module, bool? Cycle, bool? IssueComment)
    {
        public WebhookInput ToInput() => new(Url, IsActive, Project, Issue, Module, Cycle, IssueComment);
    }

    private static IResult Er(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);
    private static Task<IResult> Fr(IResult r) => Task.FromResult(r);

    private static IResult Invalid(string detail) => Results.Json(new { error = "Invalid request", detail }, statusCode: 400);

    private static async Task<T?> Body<T>(HttpContext c) where T : class
    {
        try { return await c.Request.ReadFromJsonAsync<T>(c.RequestAborted); }
        catch (Exception e) when (e is System.Text.Json.JsonException or BadHttpRequestException or InvalidOperationException) { return null; }
    }

    private static async Task<IResult> Run(Func<Task<IResult>> action, string failMsg, Func<Exception, IResult?>? map = null)
    {
        try { return await action(); }
        catch (OperationCanceledException) { throw; }
        catch (Exception e)
        {
            var r = map?.Invoke(e);
            if (r is null) Console.Error.WriteLine($"workspace-extras: {failMsg}: {e}");
            return r ?? Er(500, failMsg);
        }
    }

    // Go: ErrWorkspaceNotFound/Forbidden -> 404 "Workspace not found".
    private static IResult? Ws404(Exception e) =>
        e is WorkspaceException { Code: WsError.NotFound or WsError.Forbidden } ? Er(404, "Workspace not found") : null;

    private static IResult? MemberMap(Exception e) => Ws404(e) ?? e switch
    {
        ExtrasException { Code: ExError.MemberNotFound } => Er(404, "Member not found"),
        ExtrasException { Code: ExError.InvalidRole } => Er(400, "Invalid role"),
        _ => null,
    };

    private static IResult? InviteMap(Exception e) => Ws404(e) ?? e switch
    {
        ExtrasException { Code: ExError.InviteNotFound } => Er(404, "Invite not found"),
        ExtrasException { Code: ExError.InvalidRole } => Er(400, "Invalid role"),
        _ => null,
    };

    private static IResult? WsTokenMap(Exception e) => e switch
    {
        WorkspaceException { Code: WsError.NotFound } => Er(404, "Workspace not found"),
        WorkspaceException { Code: WsError.Forbidden } => Er(403, "Admin access required"),
        ExtrasException { Code: ExError.TokenNotFound } => Er(404, "Token not found"),
        _ => null,
    };

    private static IResult? HookMap(Exception e) => e is not ExtrasException x ? null : x.Code switch
    {
        ExError.WebhookForbidden => Er(403, "only workspace admins can manage webhooks"),
        ExError.WebhookWorkspace or ExError.WebhookNotFound => Er(404, "Not found"),
        ExError.WebhookBadUrl => Er(400, "webhook url must be a public http(s) URL"),
        _ => null,
    };

    private static object TokenJson(ApiToken t) => new
    {
        id = t.Id.ToString(), label = t.Label, description = t.Description ?? "", is_active = t.IsActive,
        last_used = t.LastUsed is null ? (DateTime?)null : DateTime.SpecifyKind(t.LastUsed.Value, DateTimeKind.Utc),
        expired_at = t.ExpiredAt is null ? (DateTime?)null : DateTime.SpecifyKind(t.ExpiredAt.Value, DateTimeKind.Utc),
        created_at = DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc),
    };

    private static DateTime? ExpiresIn(string s) => s switch
    {
        "7d" or "1 week" or "1week" => DateTime.UtcNow.AddDays(7),
        "30d" or "1 month" or "1month" => DateTime.UtcNow.AddDays(30),
        "90d" or "3 months" or "3months" => DateTime.UtcNow.AddDays(90),
        "365d" or "1 year" or "1year" => DateTime.UtcNow.AddDays(365),
        _ => null,
    };

    /// <summary>Returns (expiry, error response). Mirrors the Go handlers' expired_at / expires_in handling.</summary>
    private static (DateTime? At, IResult? Error) ParseExpiry(TokenBody b)
    {
        if (!string.IsNullOrEmpty(b.ExpiredAt))
        {
            if (!DateTimeOffset.TryParse(b.ExpiredAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) || !b.ExpiredAt.Contains('T'))
                return (null, Results.Json(new { error = "Invalid expired_at value", detail = "expected RFC3339 timestamp" }, statusCode: 400));
            return (t.UtcDateTime, null);
        }
        if (!string.IsNullOrEmpty(b.ExpiresIn))
        {
            var at = ExpiresIn(b.ExpiresIn);
            return at is null
                ? (null, Er(400, "Invalid expires_in value; use 7d, 30d, 90d, 365d, or 1 week, 1 month, 3 months, 1 year"))
                : (at, null);
        }
        return (null, null);
    }

    private static object CreatedTokenJson(string plain, TokenBody b, DateTime? expiredAt) => new
    {
        token = plain, label = b.Label, description = b.Description ?? "",
        expired_at = expiredAt is null ? (DateTime?)null : DateTime.SpecifyKind(expiredAt.Value, DateTimeKind.Utc),
        message = "Copy this token now; it will not be shown again.",
    };

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        // ---- user API tokens ----
        api.MapGet("/users/me/tokens/", (ApiTokenService s, HttpContext c) => Run(async () =>
            Results.Ok(new { tokens = (await s.ListMineAsync(c.Me().Id, c.RequestAborted)).Select(TokenJson) }), "Failed to list tokens"));

        api.MapPost("/users/me/tokens/", async (ApiTokenService s, HttpContext c) =>
        {
            var b = await Body<TokenBody>(c);
            if (b is null || string.IsNullOrEmpty(b.Label)) return Invalid("label required");
            var (at, err) = ParseExpiry(b);
            if (err is not null) return err;
            return await Run(async () =>
                Results.Json(CreatedTokenJson(await s.CreateMineAsync(c.Me().Id, b.Label, b.Description, at, c.RequestAborted), b, at), statusCode: 201),
                "Failed to create token");
        });

        api.MapDelete("/users/me/tokens/{id}/", (string id, ApiTokenService s, HttpContext c) =>
        {
            if (!Guid.TryParse(id, out var tid)) return Fr(Er(400, "Invalid token ID"));
            return Run(async () => await s.RevokeMineAsync(tid, c.Me().Id, c.RequestAborted) ? Results.NoContent() : Er(404, "Token not found"),
                "Failed to revoke token");
        });

        // ---- workspace service tokens ----
        api.MapGet("/workspaces/{slug}/tokens/", (string slug, ApiTokenService s, HttpContext c) => Run(async () =>
            Results.Ok(new { tokens = (await s.ListWorkspaceAsync(slug, c.Me().Id, c.RequestAborted)).Select(TokenJson) }),
            "Failed to list tokens", WsTokenMap));

        api.MapPost("/workspaces/{slug}/tokens/", async (string slug, ApiTokenService s, HttpContext c) =>
        {
            var b = await Body<TokenBody>(c);
            if (b is null || string.IsNullOrEmpty(b.Label)) return Invalid("label required");
            var (at, err) = ParseExpiry(b);
            if (err is not null) return err;
            return await Run(async () =>
                Results.Json(CreatedTokenJson(await s.CreateWorkspaceAsync(slug, c.Me().Id, b.Label, b.Description, at, c.RequestAborted), b, at), statusCode: 201),
                "Failed to create token", WsTokenMap);
        });

        api.MapDelete("/workspaces/{slug}/tokens/{id}/", (string slug, string id, ApiTokenService s, HttpContext c) =>
        {
            if (!Guid.TryParse(id, out var tid)) return Fr(Er(400, "Invalid token ID"));
            return Run(async () => { await s.RevokeWorkspaceAsync(slug, tid, c.Me().Id, c.RequestAborted); return Results.NoContent(); },
                "Failed to revoke token", WsTokenMap);
        });

        // ---- members ----
        api.MapPost("/workspaces/{slug}/members/leave/", (string slug, MemberInviteService s, HttpContext c) => Run(async () =>
        {
            await s.LeaveAsync(slug, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to leave workspace", e => e switch
        {
            WorkspaceException { Code: WsError.NotFound } => Er(404, "Workspace not found"),
            WorkspaceException { Code: WsError.Forbidden } => Er(400, "Owner cannot leave"),
            _ => null,
        }));

        api.MapGet("/workspaces/{slug}/members/{pk}/", (string slug, string pk, MemberInviteService s, HttpContext c) =>
        {
            if (!Guid.TryParse(pk, out var id)) return Fr(Er(400, "Invalid member id"));
            return Run(async () => Results.Ok((await s.GetMemberAsync(slug, id, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to get member", MemberMap);
        });

        api.MapPatch("/workspaces/{slug}/members/{pk}/", async (string slug, string pk, MemberInviteService s, HttpContext c) =>
        {
            if (!Guid.TryParse(pk, out var id)) return Er(400, "Invalid member id");
            var b = await Body<RoleBody>(c);
            if (b?.Role is null) return Invalid("role required");
            return await Run(async () => Results.Ok((await s.UpdateMemberRoleAsync(slug, id, c.Me().Id, b.Role.Value, c.RequestAborted)).ToJson()),
                "Failed to update member", MemberMap);
        });

        api.MapDelete("/workspaces/{slug}/members/{pk}/", (string slug, string pk, MemberInviteService s, HttpContext c) =>
        {
            if (!Guid.TryParse(pk, out var id)) return Fr(Er(400, "Invalid member id"));
            return Run(async () => { await s.DeleteMemberAsync(slug, id, c.Me().Id, c.RequestAborted); return Results.NoContent(); },
                "Failed to remove member", MemberMap);
        });

        // ---- invitations ----
        api.MapGet("/workspaces/{slug}/invitations/", (string slug, MemberInviteService s, HttpContext c) => Run(async () =>
            Results.Ok((await s.ListInvitesAsync(slug, c.Me().Id, c.RequestAborted)).Select(i => i.ToJson())), "Failed to list invitations", Ws404));

        api.MapPost("/workspaces/{slug}/invitations/", async (string slug, MemberInviteService s, HttpContext c) =>
        {
            var b = await Body<InviteBody>(c);
            if (b is null || string.IsNullOrEmpty(b.Email)) return Invalid("email required");
            var role = b.Role is null or 0 ? (short)10 : b.Role.Value;
            return await Run(async () => Results.Json((await s.CreateInviteAsync(slug, c.Me().Id, b.Email, role, c.RequestAborted)).ToJson(), statusCode: 201),
                "Failed to create invite", InviteMap);
        });

        api.MapGet("/workspaces/{slug}/invitations/{pk}/", (string slug, string pk, MemberInviteService s, HttpContext c) =>
        {
            if (!Guid.TryParse(pk, out var id)) return Fr(Er(400, "Invalid invite id"));
            return Run(async () => Results.Ok((await s.GetInviteAsync(slug, id, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to get invite", InviteMap);
        });

        api.MapDelete("/workspaces/{slug}/invitations/{pk}/", (string slug, string pk, MemberInviteService s, HttpContext c) =>
        {
            if (!Guid.TryParse(pk, out var id)) return Fr(Er(400, "Invalid invite id"));
            return Run(async () => { await s.DeleteInviteAsync(slug, id, c.Me().Id, c.RequestAborted); return Results.NoContent(); },
                "Failed to delete invite", InviteMap);
        });

        api.MapPost("/workspaces/{slug}/invitations/{pk}/join/", (string slug, string pk, MemberInviteService s, HttpContext c) =>
        {
            if (!Guid.TryParse(pk, out var id)) return Fr(Er(400, "Invalid invite id"));
            return Run(async () => Results.Ok((await s.JoinByInviteIdAsync(slug, id, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to join workspace", JoinMap);
        });

        api.MapPost("/workspaces/join/", async (MemberInviteService s, HttpContext c) =>
        {
            var b = await Body<JoinBody>(c);
            if (b is null || string.IsNullOrEmpty(b.Token)) return Invalid("token required");
            return await Run(async () => Results.Ok((await s.JoinByTokenAsync(b.Token, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to join workspace", JoinMap);
        });

        api.MapGet("/users/me/workspaces/invitations/", (MemberInviteService s, HttpContext c) => Run(async () =>
        {
            var list = await s.ListUserInvitationsAsync(c.Me().Id, c.RequestAborted);
            return list is null ? Results.Text("null", "application/json") : Results.Ok(list.Select(i => i.ToJson()));
        }, "Failed to list invitations"));

        // ---- webhooks ----
        api.MapGet("/workspaces/{slug}/webhooks/", (string slug, WebhookService s, HttpContext c) => Run(async () =>
            Results.Ok((await s.ListAsync(slug, c.Me().Id, c.RequestAborted)).Select(w => w.ToJson())), "Webhook request failed", HookMap));

        api.MapPost("/workspaces/{slug}/webhooks/", async (string slug, WebhookService s, HttpContext c) =>
        {
            var b = await Body<HookBody>(c);
            if (b is null) return Invalid("invalid body");
            return await Run(async () =>
            {
                var w = await s.CreateAsync(slug, c.Me().Id, b.ToInput(), c.RequestAborted);
                // The signing secret is returned exactly once, at creation.
                return Results.Json(new Dictionary<string, object?>
                {
                    ["id"] = w.Id, ["url"] = w.Url, ["secret_key"] = w.SecretKey, ["is_active"] = w.IsActive, ["project"] = w.Project,
                    ["issue"] = w.Issue, ["module"] = w.Module, ["cycle"] = w.Cycle, ["issue_comment"] = w.IssueComment, ["version"] = w.Version,
                    ["workspace_id"] = w.WorkspaceId, ["created_at"] = DateTime.SpecifyKind(w.CreatedAt, DateTimeKind.Utc),
                    ["updated_at"] = DateTime.SpecifyKind(w.UpdatedAt, DateTimeKind.Utc),
                }, statusCode: 201);
            }, "Webhook request failed", HookMap);
        });

        api.MapPatch("/workspaces/{slug}/webhooks/{webhookId}/", async (string slug, string webhookId, WebhookService s, HttpContext c) =>
        {
            if (!Guid.TryParse(webhookId, out var id)) return Er(400, "Invalid webhook ID");
            var b = await Body<HookBody>(c);
            if (b is null) return Invalid("invalid body");
            return await Run(async () => Results.Ok((await s.UpdateAsync(slug, c.Me().Id, id, b.ToInput(), c.RequestAborted)).ToJson()),
                "Webhook request failed", HookMap);
        });

        api.MapDelete("/workspaces/{slug}/webhooks/{webhookId}/", (string slug, string webhookId, WebhookService s, HttpContext c) =>
        {
            if (!Guid.TryParse(webhookId, out var id)) return Fr(Er(400, "Invalid webhook ID"));
            return Run(async () => { await s.DeleteAsync(slug, c.Me().Id, id, c.RequestAborted); return Results.NoContent(); }, "Webhook request failed", HookMap);
        });

        api.MapGet("/workspaces/{slug}/webhooks/{webhookId}/logs/", (string slug, string webhookId, WebhookService s, HttpContext c) =>
        {
            if (!Guid.TryParse(webhookId, out var id)) return Fr(Er(400, "Invalid webhook ID"));
            return Run(async () => Results.Ok((await s.ListLogsAsync(slug, c.Me().Id, id, c.RequestAborted)).Select(l => l.ToJson())),
                "Webhook request failed", HookMap);
        });
    }

    private static IResult? JoinMap(Exception e) => e switch
    {
        WorkspaceException { Code: WsError.NotFound } => Er(404, "Workspace not found"),
        ExtrasException { Code: ExError.InviteNotFound } => Er(404, "Invite not found or already accepted"),
        _ => null,
    };
}
