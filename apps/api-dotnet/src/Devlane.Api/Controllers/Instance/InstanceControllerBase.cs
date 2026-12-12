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

/// <summary>Instance settings/admins/setup, admin-provisioned users, auth config and the /users/me/* account endpoints.</summary>
public abstract class InstanceControllerBase : ControllerBase
{
    /// <summary>Đọc body JSON thành kiểu T, null nếu không hợp lệ.</summary>
    protected static async Task<T?> Body<T>(HttpContext c) where T : class
    {
        try
        {
            return await c.Request.ReadFromJsonAsync<T>(c.RequestAborted);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            return null;
        }
    }
    /// <summary>Trả về lỗi 400 kèm chi tiết.</summary>
    protected static IResult BadReq(string detail = "") =>
        Results.Json(new Dictionary<string, object?> { ["error"] = "Invalid request", ["detail"] = detail }, statusCode: 400);
    /// <summary>Kiểm tra người gọi có phải quản trị viên instance hay không.</summary>
    protected static async Task<bool> IsAdmin(HttpContext c) =>
        await c.RequestServices.GetRequiredService<IInstanceSettings>().IsAdminAsync(c.Me().Id, c.RequestAborted);
    protected static readonly IResult NotAdmin = Err(403, "Instance admin access required");
    /// <summary>Tạo tuỳ chọn cho cookie phiên, nhận biết HTTPS qua proxy.</summary>
    protected static CookieOptions CookieOpts(HttpContext c, TimeSpan? maxAge) => new()
    {
        Path = "/",
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        MaxAge = maxAge,
        Secure = c.Request.IsHttps || string.Equals(c.Request.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase),
    };
    /// <summary>Go userResponse (strings default to "").</summary>
    protected static object UserJson(User u) => new Dictionary<string, object?>
    {
        ["id"] = u.Id.ToString(),
        ["email"] = u.Email,
        ["username"] = u.Username,
        ["first_name"] = u.FirstName ?? "",
        ["last_name"] = u.LastName ?? "",
        ["display_name"] = u.DisplayName ?? "",
        ["avatar"] = u.Avatar ?? "",
        ["cover_image"] = u.CoverImage ?? "",
        ["is_active"] = u.IsActive,
        ["is_onboarded"] = u.IsOnboarded,
        ["is_password_autoset"] = u.IsPasswordAutoset,
        ["date_joined"] = u.DateJoined,
        ["created_at"] = u.CreatedAt,
        ["updated_at"] = u.UpdatedAt,
        ["user_timezone"] = u.UserTimezone,
    };
    /// <summary>Kiểm tra chuỗi có vượt quá số ký tự cho phép hay không.</summary>
    protected static bool Over(string? s, int max) => s is not null && s.EnumerateRunes().Count() > max;
    /// <summary>Lấy giá trị chuỗi đầu tiên tìm được theo các tên cột.</summary>
    protected static string? S(IDictionary<string, object?> r, params string[] names)
    {
        foreach (var n in names)
        {
            if (r.TryGetValue(n, out var v) && v is not null and not DBNull)
            {
                return v.ToString();
            }
        }
        return null;
    }
    /// <summary>Tạo mô tả ngắn cho một hoạt động.</summary>
    protected static string ActivityDescription(IDictionary<string, object?> r, string? field)
    {
        var comment = S(r, "comment", "comment_text");
        if (!string.IsNullOrWhiteSpace(comment))
        {
            return comment.Trim();
        }
        var verb = S(r, "verb") ?? "";
        if (verb == "created")
        {
            return "Created issue";
        }
        if (verb == "deleted")
        {
            return "Deleted issue";
        }
        if (string.IsNullOrEmpty(field))
        {
            verb = verb.Trim();
            return verb == "" ? verb : char.ToUpperInvariant(verb[0]) + verb[1..];
        }
        var f = field.Replace('_', ' ');
        var oldV = S(r, "old_value");
        var newV = S(r, "new_value");
        if (oldV is not null && newV is not null)
        {
            return $"Updated {f} from {oldV} to {newV}";
        }
        if (newV is not null)
        {
            return $"Updated {f} to {newV}";
        }
        if (oldV is not null)
        {
            return $"Updated {f} from {oldV}";
        }
        return $"Updated {f}";
    }
}
