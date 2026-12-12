using Devlane.Application.Caching;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Common;

/// <summary>
/// Port of Go middleware.RateLimit: caps requests per client IP to <paramref name="limit"/> per fixed window, backed by Redis.
/// Fails open when Redis is disabled or errors. 429 body: {"error":"Too many requests, please try again later"}.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RateLimitAttribute(string prefix, int limit, int windowMinutes) : ActionFilterAttribute
{
    /// <inheritdoc />
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (await IsAllowedAsync(context.HttpContext))
        {
            await next();
            return;
        }

        await ApiResults.Err(StatusCodes.Status429TooManyRequests, "Too many requests, please try again later").ExecuteAsync(context.HttpContext);
        context.Result = new EmptyResult();
    }

    /// <summary>Kiểm tra request có còn trong giới hạn tần suất hay không; không có Redis thì luôn cho qua.</summary>
    private async Task<bool> IsAllowedAsync(HttpContext http)
    {
        var redis = http.RequestServices.GetService<IRedisService>();
        if (redis is null || !redis.Enabled)
        {
            return true;
        }

        // Go disables trusted proxies, so the key is the real remote address (never X-Forwarded-For).
        var ip = http.Connection.RemoteIpAddress?.ToString() ?? "";
        try
        {
            return await redis.AllowAsync(RedisKeys.PrefixRateLimit + prefix + ":" + ip, limit, TimeSpan.FromMinutes(windowMinutes));
        }
        catch
        {
            return true;
        }
    }
}
