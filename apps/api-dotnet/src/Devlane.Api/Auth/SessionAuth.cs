using Devlane.Domain.Users;

namespace Devlane.Api.Auth;

public static class SessionAuth
{
    public const string Scheme = "Session";
    public const string CookieName = "session_id";
    public const string UserItemKey = "user";

    /// <summary>Lấy người dùng đã xác thực của request, null nếu chưa đăng nhập.</summary>
    public static User? GetUser(this HttpContext c) => c.Items[UserItemKey] as User;

    /// <summary>Lấy khoá phiên từ cookie hoặc header Authorization dạng Bearer.</summary>
    public static string SessionKey(HttpContext c)
    {
        if (c.Request.Cookies.TryGetValue(CookieName, out var k) && k != "")
        {
            return k;
        }

        var h = c.Request.Headers.Authorization.ToString();
        return h.Length > 7 && h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? h[7..].Trim() : "";
    }
}
