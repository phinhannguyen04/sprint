using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Api.Contracts.WorkspaceExtras;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Webhooks;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.WorkspaceExtras;

/// <summary>API tokens, workspace member routes, invitations and webhook CRUD.</summary>
public abstract class WorkspaceExtrasControllerBase : ApiControllerBase
{
    /// <summary>Trả về lỗi 400 kèm chi tiết.</summary>
    protected static IResult Invalid(string detail) => Results.Json(new { error = "Invalid request", detail }, statusCode: 400);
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
    /// <summary>Trả về thời điểm hết hạn tính từ expired_at hoặc expires_in, hoặc phản hồi lỗi.</summary>
    protected static (DateTime? At, IResult? Error) ParseExpiry(CreateApiTokenRequest b)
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
                ? (null, Err(400, "Invalid expires_in value; use 7d, 30d, 90d, 365d, or 1 week, 1 month, 3 months, 1 year"))
                : (at, null);
        }
        return (null, null);
    }
    /// <summary>Tạo phản hồi chứa token gốc, chỉ hiển thị một lần khi tạo.</summary>
    protected static object CreatedTokenJson(string plain, CreateApiTokenRequest b, DateTime? expiredAt) => new
    {
        token = plain,
        label = b.Label,
        description = b.Description ?? "",
        expired_at = expiredAt is null ? (DateTime?)null : DateTime.SpecifyKind(expiredAt.Value, DateTimeKind.Utc),
        message = "Copy this token now; it will not be shown again.",
    };
}
