using Devlane.Api.Auth;
using Devlane.Domain.Users;

namespace Devlane.Api.Common;

public static class ApiResults
{
    /// <summary>Go-style error body: {"error": "..."}.</summary>
    public static IResult Err(int status, string msg) => Results.Json(new { error = msg }, statusCode: status);

    /// <summary>Lấy người dùng đang đăng nhập (chỉ dùng cho endpoint yêu cầu xác thực).</summary>
    public static User Me(this HttpContext c) => c.GetUser()!;
}
