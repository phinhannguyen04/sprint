using Devlane.Api.Auth;
using Devlane.Api.Models;

namespace Devlane.Api.Http;

public static class Api
{
    /// <summary>Go-style error body: {"error": "..."}.</summary>
    public static IResult Err(int status, string msg) => Results.Json(new { error = msg }, statusCode: status);

    public static User Me(this HttpContext c) => c.GetUser()!;
}
