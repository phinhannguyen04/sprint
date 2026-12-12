using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using StackExchange.Redis;

namespace Devlane.Api.Features.Infra;

/// <summary>Key prefixes and TTLs (port of Go internal/redis/cache.go).</summary>
public static class RedisKeys
{
    public const string PrefixMagicLink = "magic_";
    public const string PrefixMagicCodeLogin = "logincode_";
    public const string PrefixLock = "lock_";
    public const string PrefixCache = "cache_";
    public const string PrefixRateLimit = "ratelimit_";
    public const string PrefixMagicCodeVerifyFail = "mcvf_";

    public static readonly TimeSpan MagicLinkTtl = TimeSpan.FromSeconds(600);
    public static readonly TimeSpan MagicCodeLoginTtl = TimeSpan.FromSeconds(600);
    public const int MagicCodeMaxAttempts = 10;
    public static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(300);
    public static readonly TimeSpan MagicCodeVerifyFailWindow = TimeSpan.FromMinutes(15);
    public const int MagicCodeVerifyFailMax = 10;

    public static string LoginCodeKey(string email) => PrefixMagicCodeLogin + email.Trim().ToLowerInvariant();

    public static string MagicCodeVerifyFailKey(string email)
    {
        var sum = SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()));
        return PrefixMagicCodeVerifyFail + Convert.ToHexString(sum).ToLowerInvariant();
    }
}

public sealed class MagicLinkData
{
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("token")] public string Token { get; set; } = "";
    [JsonPropertyName("current_attempt")] public int CurrentAttempt { get; set; }
}

public sealed class MagicCodeLoginData
{
    [JsonPropertyName("m")] public string CodeMac { get; set; } = "";
    [JsonPropertyName("a")] public int Attempts { get; set; }
    [JsonPropertyName("it"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? InviteToken { get; set; }
    [JsonPropertyName("su")] public bool IsSignup { get; set; }
}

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

public sealed class NullRedisService : IRedisService
{
    public bool Enabled => false;
    public Task<string?> GetAsync(string key) => Task.FromResult<string?>(null);
    public Task SetAsync(string key, string value, TimeSpan? ttl = null) => Task.CompletedTask;
    public Task DeleteAsync(params string[] keys) => Task.CompletedTask;
    public Task<bool> ExistsAsync(string key) => Task.FromResult(false);
    public Task<T?> CacheGetAsync<T>(string key) => Task.FromResult<T?>(default);
    public Task CacheSetAsync<T>(string key, T value, TimeSpan ttl) => Task.CompletedTask;
    public Task<bool> AcquireLockAsync(string lockId, TimeSpan? expire = null) => Task.FromResult(true);
    public Task ReleaseLockAsync(string lockId) => Task.CompletedTask;
    public Task<bool> AllowAsync(string key, int limit, TimeSpan window) => Task.FromResult(true);
    public Task<long> CountAsync(string key) => Task.FromResult(0L);
    public Task SetMagicLinkAsync(string email, string token, int attempt, TimeSpan? ttl = null) => Task.CompletedTask;
    public Task<MagicLinkData?> GetMagicLinkAsync(string email) => Task.FromResult<MagicLinkData?>(null);
    public Task DeleteMagicLinkAsync(string email) => Task.CompletedTask;
    public Task SetMagicCodeLoginAsync(string email, MagicCodeLoginData data, TimeSpan? ttl = null) => Task.CompletedTask;
    public Task<MagicCodeLoginData?> GetMagicCodeLoginAsync(string email) => Task.FromResult<MagicCodeLoginData?>(null);
    public Task DeleteMagicCodeLoginAsync(string email) => Task.CompletedTask;
    public Task BumpMagicCodeLoginFailedAttemptAsync(string email) => Task.CompletedTask;
    public Task SetRequestOriginAsync(string entityId, string origin, TimeSpan? ttl = null) => Task.CompletedTask;
    public Task<string> GetRequestOriginAsync(string entityId) => Task.FromResult("");
    public Task<long> MagicCodeVerifyFailCountAsync(string email) => Task.FromResult(0L);
    public Task BumpMagicCodeVerifyFailAsync(string email) => Task.CompletedTask;
    public Task ResetMagicCodeVerifyFailAsync(string email) => Task.CompletedTask;
}

public sealed class RedisService : IRedisService, IDisposable
{
    private readonly IConnectionMultiplexer _mux;
    private IDatabase Db => _mux.GetDatabase();
    private static Expiration Exp(TimeSpan? ttl, TimeSpan? dflt) =>
        ttl is { } t && t > TimeSpan.Zero ? new Expiration(t) : dflt is { } d ? new Expiration(d) : Expiration.Default;
    public RedisService(IConnectionMultiplexer mux) => _mux = mux;
    public bool Enabled => true;
    public void Dispose() => _mux.Dispose();

    public static RedisService? TryConnect(string addr, string? password, int db, ILogger log)
    {
        try
        {
            var opt = ConfigurationOptions.Parse(addr);
            opt.Password = string.IsNullOrEmpty(password) ? null : password;
            opt.DefaultDatabase = db;
            opt.AbortOnConnectFail = true;
            opt.ConnectTimeout = 2000;
            opt.SyncTimeout = 3000;
            opt.ConnectRetry = 1;
            var mux = ConnectionMultiplexer.Connect(opt);
            mux.GetDatabase().Ping();
            log.LogInformation("redis connected addr={Addr}", addr);
            return new RedisService(mux);
        }
        catch (Exception ex)
        {
            log.LogWarning("redis unavailable, continuing without it: {Error}", ex.Message);
            return null;
        }
    }

    public async Task<string?> GetAsync(string key) { var v = await Db.StringGetAsync(key); return v.HasValue ? (string?)v : null; }
    public Task SetAsync(string key, string value, TimeSpan? ttl = null) =>
        Db.StringSetAsync(key, value, Exp(ttl, null));
    public Task DeleteAsync(params string[] keys) => Db.KeyDeleteAsync(keys.Select(k => (RedisKey)k).ToArray());
    public Task<bool> ExistsAsync(string key) => Db.KeyExistsAsync(key);

    public async Task<T?> CacheGetAsync<T>(string key)
    {
        var v = await Db.StringGetAsync(RedisKeys.PrefixCache + key);
        return v.HasValue ? JsonSerializer.Deserialize<T>((string)v!) : default;
    }
    public Task CacheSetAsync<T>(string key, T value, TimeSpan ttl) =>
        Db.StringSetAsync(RedisKeys.PrefixCache + key, JsonSerializer.Serialize(value), Exp(ttl, null));

    public Task<bool> AcquireLockAsync(string lockId, TimeSpan? expire = null) =>
        Db.StringSetAsync(RedisKeys.PrefixLock + lockId, "1", expire is { } e && e > TimeSpan.Zero ? e : RedisKeys.LockTtl, When.NotExists);
    public Task ReleaseLockAsync(string lockId) => Db.KeyDeleteAsync(RedisKeys.PrefixLock + lockId);

    public async Task<bool> AllowAsync(string key, int limit, TimeSpan window)
    {
        var n = await Db.StringIncrementAsync(key);
        if (n == 1) await Db.KeyExpireAsync(key, window);
        else
        {
            // Safety net: recover a missing TTL if the first Expire failed transiently.
            var ttl = await Db.KeyTimeToLiveAsync(key);
            if (ttl is null) { try { await Db.KeyExpireAsync(key, window); } catch { } }
        }
        return n <= limit;
    }

    public async Task<long> CountAsync(string key)
    {
        var v = await Db.StringGetAsync(key);
        return v.HasValue && v.TryParse(out long n) ? n : 0;
    }

    public Task SetMagicLinkAsync(string email, string token, int attempt, TimeSpan? ttl = null) =>
        Db.StringSetAsync(RedisKeys.PrefixMagicLink + email,
            JsonSerializer.Serialize(new MagicLinkData { Email = email, Token = token, CurrentAttempt = attempt }),
            ttl is { } t && t > TimeSpan.Zero ? t : RedisKeys.MagicLinkTtl);

    public async Task<MagicLinkData?> GetMagicLinkAsync(string email)
    {
        var v = await Db.StringGetAsync(RedisKeys.PrefixMagicLink + email);
        return v.HasValue ? JsonSerializer.Deserialize<MagicLinkData>((string)v!) : null;
    }
    public Task DeleteMagicLinkAsync(string email) => Db.KeyDeleteAsync(RedisKeys.PrefixMagicLink + email);

    public Task SetMagicCodeLoginAsync(string email, MagicCodeLoginData data, TimeSpan? ttl = null) =>
        Db.StringSetAsync(RedisKeys.LoginCodeKey(email), JsonSerializer.Serialize(data),
            ttl is { } t && t > TimeSpan.Zero ? t : RedisKeys.MagicCodeLoginTtl);

    public async Task<MagicCodeLoginData?> GetMagicCodeLoginAsync(string email)
    {
        var v = await Db.StringGetAsync(RedisKeys.LoginCodeKey(email));
        return v.HasValue ? JsonSerializer.Deserialize<MagicCodeLoginData>((string)v!) : null;
    }
    public Task DeleteMagicCodeLoginAsync(string email) => Db.KeyDeleteAsync(RedisKeys.LoginCodeKey(email));

    public async Task BumpMagicCodeLoginFailedAttemptAsync(string email)
    {
        var key = RedisKeys.LoginCodeKey(email);
        var data = await GetMagicCodeLoginAsync(email);
        if (data is null) return;
        data.Attempts++;
        if (data.Attempts >= RedisKeys.MagicCodeMaxAttempts) { await DeleteMagicCodeLoginAsync(email); return; }
        var ttl = await Db.KeyTimeToLiveAsync(key) ?? RedisKeys.MagicCodeLoginTtl;
        await Db.StringSetAsync(key, JsonSerializer.Serialize(data), ttl);
    }

    public Task SetRequestOriginAsync(string entityId, string origin, TimeSpan? ttl = null) =>
        Db.StringSetAsync("origin_" + entityId, origin, ttl is { } t && t > TimeSpan.Zero ? t : TimeSpan.FromSeconds(600));
    public async Task<string> GetRequestOriginAsync(string entityId) => (string?)await Db.StringGetAsync("origin_" + entityId) ?? "";

    public Task<long> MagicCodeVerifyFailCountAsync(string email) => CountAsync(RedisKeys.MagicCodeVerifyFailKey(email));
    public async Task BumpMagicCodeVerifyFailAsync(string email) =>
        await AllowAsync(RedisKeys.MagicCodeVerifyFailKey(email), RedisKeys.MagicCodeVerifyFailMax, RedisKeys.MagicCodeVerifyFailWindow);
    public Task ResetMagicCodeVerifyFailAsync(string email) => DeleteAsync(RedisKeys.MagicCodeVerifyFailKey(email));
}
