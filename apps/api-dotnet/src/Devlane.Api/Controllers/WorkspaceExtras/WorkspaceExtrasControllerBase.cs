using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Webhooks;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.WorkspaceExtras;

/// <summary>API tokens, workspace member routes, invitations and webhook CRUD.</summary>
public abstract class WorkspaceExtrasControllerBase : ControllerBase
{
    public sealed record TokenBody(string? Label, string? Description, string? ExpiresIn, string? ExpiredAt);
    public sealed record RoleBody(short? Role);
    public sealed record InviteBody(string? Email, short? Role);
    public sealed record JoinBody(string? Token);
    public sealed record HookBody(string? Url, bool? IsActive, bool? Project, bool? Issue, bool? Module, bool? Cycle, bool? IssueComment)
    {
        /// <summary>Chuyển body webhook thành đầu vào của service.</summary>
        public WebhookInput ToInput() => new(Url, IsActive, Project, Issue, Module, Cycle, IssueComment);
    }
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Er(int status, string msg) => ApiResults.Err(status, msg);
    /// <summary>Bọc kết quả thành Task đã hoàn thành.</summary>
    protected static Task<IResult> Fr(IResult r) => Task.FromResult(r);
    /// <summary>Trả về lỗi 400 kèm chi tiết.</summary>
    protected static IResult Invalid(string detail) => Results.Json(new { error = "Invalid request", detail }, statusCode: 400);
    /// <summary>Đọc body JSON thành kiểu T, null nếu không hợp lệ.</summary>
    protected static async Task<T?> Body<T>(HttpContext c) where T : class
    {
        try
        {
            return await c.Request.ReadFromJsonAsync<T>(c.RequestAborted);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or BadHttpRequestException or InvalidOperationException)
        {
            return null;
        }
    }
    /// <summary>Chạy một action và chuyển ngoại lệ thành phản hồi theo hàm ánh xạ.</summary>
    protected static async Task<IResult> Run(Func<Task<IResult>> action, string failMsg, Func<Exception, IResult?>? map = null)
    {
        try
        {
            return await action();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            var r = map?.Invoke(e);
            if (r is null)
            {
                Console.Error.WriteLine($"workspace-extras: {failMsg}: {e}");
            }
            return r ?? Er(500, failMsg);
        }
    }
    // Go: ErrWorkspaceNotFound/Forbidden -> 404 "Workspace not found".
    /// <summary>Ánh xạ lỗi workspace thành 404.</summary>
    protected static IResult? Ws404(Exception e) =>
        e is WorkspaceException { Code: WsError.NotFound or WsError.Forbidden } ? Er(404, "Workspace not found") : null;
    /// <summary>Ánh xạ lỗi thành viên thành phản hồi HTTP.</summary>
    protected static IResult? MemberMap(Exception e) => Ws404(e) ?? e switch
    {
        ExtrasException { Code: ExError.MemberNotFound } => Er(404, "Member not found"),
        ExtrasException { Code: ExError.InvalidRole } => Er(400, "Invalid role"),
        _ => null,
    };
    /// <summary>Ánh xạ lỗi lời mời thành phản hồi HTTP.</summary>
    protected static IResult? InviteMap(Exception e) => Ws404(e) ?? e switch
    {
        ExtrasException { Code: ExError.InviteNotFound } => Er(404, "Invite not found"),
        ExtrasException { Code: ExError.InvalidRole } => Er(400, "Invalid role"),
        _ => null,
    };
    /// <summary>Ánh xạ lỗi token workspace thành phản hồi HTTP.</summary>
    protected static IResult? WsTokenMap(Exception e) => e switch
    {
        WorkspaceException { Code: WsError.NotFound } => Er(404, "Workspace not found"),
        WorkspaceException { Code: WsError.Forbidden } => Er(403, "Admin access required"),
        ExtrasException { Code: ExError.TokenNotFound } => Er(404, "Token not found"),
        _ => null,
    };
    /// <summary>Ánh xạ lỗi webhook thành phản hồi HTTP.</summary>
    protected static IResult? HookMap(Exception e) => e is not ExtrasException x ? null : x.Code switch
    {
        ExError.WebhookForbidden => Er(403, "only workspace admins can manage webhooks"),
        ExError.WebhookWorkspace or ExError.WebhookNotFound => Er(404, "Not found"),
        ExError.WebhookBadUrl => Er(400, "webhook url must be a public http(s) URL"),
        _ => null,
    };
    /// <summary>Chuyển API token thành object JSON, không lộ chuỗi token.</summary>
    protected static object TokenJson(ApiToken t) => new
    {
        id = t.Id.ToString(),
        label = t.Label,
        description = t.Description ?? "",
        is_active = t.IsActive,
        last_used = t.LastUsed is null ? (DateTime?)null : DateTime.SpecifyKind(t.LastUsed.Value, DateTimeKind.Utc),
        expired_at = t.ExpiredAt is null ? (DateTime?)null : DateTime.SpecifyKind(t.ExpiredAt.Value, DateTimeKind.Utc),
        created_at = DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc),
    };
    /// <summary>Tính thời điểm hết hạn từ khoảng thời gian dạng chuỗi.</summary>
    protected static DateTime? ExpiresIn(string s) => s switch
    {
        "7d" or "1 week" or "1week" => DateTime.UtcNow.AddDays(7),
        "30d" or "1 month" or "1month" => DateTime.UtcNow.AddDays(30),
        "90d" or "3 months" or "3months" => DateTime.UtcNow.AddDays(90),
        "365d" or "1 year" or "1year" => DateTime.UtcNow.AddDays(365),
        _ => null,
    };
    /// <summary>Returns (expiry, error response). Mirrors the Go handlers' expired_at / expires_in handling.</summary>
    protected static (DateTime? At, IResult? Error) ParseExpiry(TokenBody b)
    {
        if (!string.IsNullOrEmpty(b.ExpiredAt))
        {
            if (!DateTimeOffset.TryParse(b.ExpiredAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) || !b.ExpiredAt.Contains('T'))
            {
                return (null, Results.Json(new { error = "Invalid expired_at value", detail = "expected RFC3339 timestamp" }, statusCode: 400));
            }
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
    /// <summary>Tạo phản hồi chứa token gốc, chỉ hiển thị một lần khi tạo.</summary>
    protected static object CreatedTokenJson(string plain, TokenBody b, DateTime? expiredAt) => new
    {
        token = plain,
        label = b.Label,
        description = b.Description ?? "",
        expired_at = expiredAt is null ? (DateTime?)null : DateTime.SpecifyKind(expiredAt.Value, DateTimeKind.Utc),
        message = "Copy this token now; it will not be shown again.",
    };
    /// <summary>Ánh xạ lỗi tham gia workspace thành phản hồi HTTP.</summary>
    protected static IResult? JoinMap(Exception e) => e switch
    {
        WorkspaceException { Code: WsError.NotFound } => Er(404, "Workspace not found"),
        ExtrasException { Code: ExError.InviteNotFound } => Er(404, "Invite not found or already accepted"),
        _ => null,
    };
}
