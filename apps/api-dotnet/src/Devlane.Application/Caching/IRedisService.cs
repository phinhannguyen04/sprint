namespace Devlane.Application.Caching;

/// <summary>
/// Optional Redis. When Redis is unreachable the registered instance is <see cref="NullRedisService"/> (Enabled=false):
/// reads return null/0, writes are no-ops and <c>Allow</c> returns true (fail open), exactly like Go's nil *redis.Client.
/// Real implementation also swallows nothing: callers that must fail open should catch (see RateLimit).
/// </summary>
public interface IRedisService
{
    bool Enabled { get; }
    Task<string?> GetAsync(string key);
    Task SetAsync(string key, string value, TimeSpan? ttl = null);
    Task DeleteAsync(params string[] keys);
    Task<bool> ExistsAsync(string key);

    Task<T?> CacheGetAsync<T>(string key);
    Task CacheSetAsync<T>(string key, T value, TimeSpan ttl);

    Task<bool> AcquireLockAsync(string lockId, TimeSpan? expire = null);
    Task ReleaseLockAsync(string lockId);

    /// <summary>Fixed-window counter: INCR, set TTL on first hit. Returns true while within limit.</summary>
    Task<bool> AllowAsync(string key, int limit, TimeSpan window);
    /// <summary>Peek a counter without incrementing (0 if unset).</summary>
    Task<long> CountAsync(string key);

    Task SetMagicLinkAsync(string email, string token, int attempt, TimeSpan? ttl = null);
    Task<MagicLinkData?> GetMagicLinkAsync(string email);
    Task DeleteMagicLinkAsync(string email);

    Task SetMagicCodeLoginAsync(string email, MagicCodeLoginData data, TimeSpan? ttl = null);
    Task<MagicCodeLoginData?> GetMagicCodeLoginAsync(string email);
    Task DeleteMagicCodeLoginAsync(string email);
    Task BumpMagicCodeLoginFailedAttemptAsync(string email);

    Task SetRequestOriginAsync(string entityId, string origin, TimeSpan? ttl = null);
    Task<string> GetRequestOriginAsync(string entityId);

    Task<long> MagicCodeVerifyFailCountAsync(string email);
    Task BumpMagicCodeVerifyFailAsync(string email);
    Task ResetMagicCodeVerifyFailAsync(string email);
}
