namespace Devlane.Api.Common;

public static class JsonBodyGuard
{
    /// <summary>Body bắt buộc: không đọc được thì báo 400 {error:"Invalid request"}.</summary>
    public static T Require<T>(T? body) where T : class => body ?? throw new BadBody("Invalid request", "invalid JSON");
}
