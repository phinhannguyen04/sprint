using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Devlane.Application.Integrations.GitHub;
using Devlane.Application.Webhooks;
using Devlane.Domain.Integrations;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Integrations;

/// <summary>
/// Integrations (GitHub App, Slack), CSV importer, workspace exports and the wiring leftovers (real mailers, instance-backed SMTP settings,
/// webhook_logs sink and the <see cref="IWebhookPublisher"/> other features call on entity changes).
/// </summary>
public abstract class IntegrationsControllerBase : ControllerBase
{
    /// <summary>Trả về lỗi JSON với mã trạng thái.</summary>
    protected static IResult Err(int status, string msg) => ApiResults.Err(status, msg);
    /// <summary>Trả về lỗi 400 kèm chi tiết.</summary>
    protected static IResult Bad(string detail) => Results.Json(new { error = "Invalid request", detail }, statusCode: 400);
    /// <summary>Kiểm tra request có đi qua HTTPS hay không.</summary>
    protected static bool IsSecure(HttpContext c) =>
        c.Request.IsHttps || string.Equals(c.Request.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase);
    /// <summary>Tạo tuỳ chọn cookie có thời hạn.</summary>
    protected static CookieOptions Cookie(HttpContext c, int maxAgeSeconds) => new()
    {
        Path = "/",
        MaxAge = TimeSpan.FromSeconds(maxAgeSeconds),
        HttpOnly = true,
        Secure = IsSecure(c),
        SameSite = SameSiteMode.Lax,
    };
    /// <summary>Sinh chuỗi state ngẫu nhiên gắn với slug để chống CSRF.</summary>
    protected static string NewState(string slug) => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() + ":" + slug;
    /// <summary>Mã hoá một giá trị cho query string.</summary>
    protected static string Q(string s) => Uri.EscapeDataString(s).Replace("%20", "+");
    /// <summary>Đọc body thành JsonObject, null nếu không hợp lệ.</summary>
    protected static async Task<JsonObject?> ReadObject(HttpContext c)
    {
        try
        {
            return await c.Request.ReadFromJsonAsync<JsonObject>(c.RequestAborted);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            return null;
        }
    }
    /// <summary>Chuyển hướng về trang cài đặt của web kèm kết quả kết nối.</summary>
    protected static IResult Redirect(AppConfig cfg, string slug, string provider, string errMsg)
    {
        var target = cfg.AppBaseUrl.TrimEnd('/');
        target += slug != "" ? "/" + Uri.EscapeDataString(slug) + "/settings" : "/";
        target += "?" + (errMsg != "" ? "error=" + Q(errMsg) : "connected=" + Q(provider)) + "&section=integrations";
        return Results.Redirect(target, permanent: false, preserveMethod: true);
    }
    /// <summary>Xoá một cookie tạm.</summary>
    protected static void ClearCookie(HttpContext c, string name) =>
        c.Response.Cookies.Delete(name, new CookieOptions { Path = "/", HttpOnly = true, Secure = IsSecure(c), SameSite = SameSiteMode.Lax });
}
