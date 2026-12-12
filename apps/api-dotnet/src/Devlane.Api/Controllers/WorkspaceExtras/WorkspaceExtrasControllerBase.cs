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
}
