namespace Devlane.Api.Features.Infra;

/// <summary>
/// Port of Go middleware.RateLimit: caps requests per client IP to <c>limit</c> per fixed <c>window</c>, backed by Redis.
/// Fails open when Redis is disabled or errors. 429 body: {"error":"Too many requests, please try again later"}.
/// Attach with: <c>group.MapPost("/x", ...).RateLimit("x", 20, TimeSpan.FromMinutes(15));</c>
/// </summary>
public static class RateLimitExtensions
{
    public static TBuilder RateLimit<TBuilder>(this TBuilder builder, string prefix, int limit, TimeSpan window)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (ctx, next) =>
        {
            var rdb = ctx.HttpContext.RequestServices.GetService<IRedisService>();
            if (rdb is null || !rdb.Enabled) return await next(ctx);
            // Go disables trusted proxies, so the key is the real remote address (never X-Forwarded-For).
            var ip = ctx.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
            bool ok;
            try { ok = await rdb.AllowAsync(RedisKeys.PrefixRateLimit + prefix + ":" + ip, limit, window); }
            catch { return await next(ctx); }
            if (!ok) return Devlane.Api.Http.Api.Err(StatusCodes.Status429TooManyRequests, "Too many requests, please try again later");
            return await next(ctx);
        });
}
