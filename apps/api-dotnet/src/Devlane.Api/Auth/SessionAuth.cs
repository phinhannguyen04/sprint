using Devlane.Domain.Users;

namespace Devlane.Api.Auth;

public static class SessionAuth
{
    public const string Scheme = "Session";
    public const string CookieName = "session_id";
    public const string UserItemKey = "user";

    public static User? GetUser(this HttpContext c) => c.Items[UserItemKey] as User;

    public static string SessionKey(HttpContext c)
    {
        if (c.Request.Cookies.TryGetValue(CookieName, out var k) && k != "") return k;
        var h = c.Request.Headers.Authorization.ToString();
        return h.Length > 7 && h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? h[7..].Trim() : "";
    }
}
