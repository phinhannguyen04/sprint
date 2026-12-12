using System.Text.Json;
using Devlane.Application.Caching;
using StackExchange.Redis;

namespace Devlane.Infrastructure.Caching;

public sealed class RedisService : IRedisService, IDisposable
{
    private readonly IConnectionMultiplexer _mux;
    private IDatabase Db => _mux.GetDatabase();
    /// <summary>Chọn thời gian hết hạn: ttl nếu hợp lệ, ngược lại dùng mặc định.</summary>
    private static Expiration Exp(TimeSpan? ttl, TimeSpan? dflt) =>
        ttl is { } t && t > TimeSpan.Zero ? new Expiration(t) : dflt is { } d ? new Expiration(d) : Expiration.Default;
    /// <summary>Khởi tạo service với kết nối Redis.</summary>
    public RedisService(IConnectionMultiplexer mux) => _mux = mux;
    public bool Enabled => true;
    /// <summary>Đóng kết nối Redis.</summary>
    public void Dispose() => _mux.Dispose();

    /// <summary>Thử kết nối Redis, trả về null và ghi cảnh báo nếu thất bại.</summary>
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

    /// <inheritdoc />
    public async Task<string?> GetAsync(string key)
    {
        var v = await Db.StringGetAsync(key);
        return v.HasValue ? (string?)v : null;
    }
    /// <inheritdoc />
    public Task SetAsync(string key, string value, TimeSpan? ttl = null) =>
        Db.StringSetAsync(key, value, Exp(ttl, null));
    /// <inheritdoc />
    public Task DeleteAsync(params string[] keys) => Db.KeyDeleteAsync(keys.Select(k => (RedisKey)k).ToArray());
    /// <inheritdoc />
    public Task<bool> ExistsAsync(string key) => Db.KeyExistsAsync(key);

    /// <inheritdoc />
    public async Task<T?> CacheGetAsync<T>(string key)
    {
        var v = await Db.StringGetAsync(RedisKeys.PrefixCache + key);
        return v.HasValue ? JsonSerializer.Deserialize<T>((string)v!) : default;
    }
    /// <inheritdoc />
    public Task CacheSetAsync<T>(string key, T value, TimeSpan ttl) =>
        Db.StringSetAsync(RedisKeys.PrefixCache + key, JsonSerializer.Serialize(value), Exp(ttl, null));

    /// <inheritdoc />
    public Task<bool> AcquireLockAsync(string lockId, TimeSpan? expire = null) =>
        Db.StringSetAsync(RedisKeys.PrefixLock + lockId, "1", expire is { } e && e > TimeSpan.Zero ? e : RedisKeys.LockTtl, When.NotExists);
    /// <inheritdoc />
    public Task ReleaseLockAsync(string lockId) => Db.KeyDeleteAsync(RedisKeys.PrefixLock + lockId);

    /// <inheritdoc />
    public async Task<bool> AllowAsync(string key, int limit, TimeSpan window)
    {
        var n = await Db.StringIncrementAsync(key);
        if (n == 1)
        {
            await Db.KeyExpireAsync(key, window);
        }
        else
        {
            // Safety net: recover a missing TTL if the first Expire failed transiently.
            var ttl = await Db.KeyTimeToLiveAsync(key);
            if (ttl is null)
            {
                try
                {
                    await Db.KeyExpireAsync(key, window);
                }
                catch { }
            }
        }
        return n <= limit;
    }

    /// <inheritdoc />
    public async Task<long> CountAsync(string key)
    {
        var v = await Db.StringGetAsync(key);
        return v.HasValue && v.TryParse(out long n) ? n : 0;
    }

    /// <inheritdoc />
    public Task SetMagicLinkAsync(string email, string token, int attempt, TimeSpan? ttl = null) =>
        Db.StringSetAsync(RedisKeys.PrefixMagicLink + email,
            JsonSerializer.Serialize(new MagicLinkData { Email = email, Token = token, CurrentAttempt = attempt }),
            ttl is { } t && t > TimeSpan.Zero ? t : RedisKeys.MagicLinkTtl);

    /// <inheritdoc />
    public async Task<MagicLinkData?> GetMagicLinkAsync(string email)
    {
        var v = await Db.StringGetAsync(RedisKeys.PrefixMagicLink + email);
        return v.HasValue ? JsonSerializer.Deserialize<MagicLinkData>((string)v!) : null;
    }
    /// <inheritdoc />
    public Task DeleteMagicLinkAsync(string email) => Db.KeyDeleteAsync(RedisKeys.PrefixMagicLink + email);

    /// <inheritdoc />
    public Task SetMagicCodeLoginAsync(string email, MagicCodeLoginData data, TimeSpan? ttl = null) =>
        Db.StringSetAsync(RedisKeys.LoginCodeKey(email), JsonSerializer.Serialize(data),
            ttl is { } t && t > TimeSpan.Zero ? t : RedisKeys.MagicCodeLoginTtl);

    /// <inheritdoc />
    public async Task<MagicCodeLoginData?> GetMagicCodeLoginAsync(string email)
    {
        var v = await Db.StringGetAsync(RedisKeys.LoginCodeKey(email));
        return v.HasValue ? JsonSerializer.Deserialize<MagicCodeLoginData>((string)v!) : null;
    }
    /// <inheritdoc />
    public Task DeleteMagicCodeLoginAsync(string email) => Db.KeyDeleteAsync(RedisKeys.LoginCodeKey(email));

    /// <inheritdoc />
    public async Task BumpMagicCodeLoginFailedAttemptAsync(string email)
    {
        var key = RedisKeys.LoginCodeKey(email);
        var data = await GetMagicCodeLoginAsync(email);
        if (data is null)
        {
            return;
        }
        data.Attempts++;
        if (data.Attempts >= RedisKeys.MagicCodeMaxAttempts)
        {
            await DeleteMagicCodeLoginAsync(email);
            return;
        }
        var ttl = await Db.KeyTimeToLiveAsync(key) ?? RedisKeys.MagicCodeLoginTtl;
        await Db.StringSetAsync(key, JsonSerializer.Serialize(data), ttl);
    }

    /// <inheritdoc />
    public Task SetRequestOriginAsync(string entityId, string origin, TimeSpan? ttl = null) =>
        Db.StringSetAsync("origin_" + entityId, origin, ttl is { } t && t > TimeSpan.Zero ? t : TimeSpan.FromSeconds(600));
    /// <inheritdoc />
    public async Task<string> GetRequestOriginAsync(string entityId) => (string?)await Db.StringGetAsync("origin_" + entityId) ?? "";

    /// <inheritdoc />
    public Task<long> MagicCodeVerifyFailCountAsync(string email) => CountAsync(RedisKeys.MagicCodeVerifyFailKey(email));
    /// <inheritdoc />
    public async Task BumpMagicCodeVerifyFailAsync(string email) =>
        await AllowAsync(RedisKeys.MagicCodeVerifyFailKey(email), RedisKeys.MagicCodeVerifyFailMax, RedisKeys.MagicCodeVerifyFailWindow);
    /// <inheritdoc />
    public Task ResetMagicCodeVerifyFailAsync(string email) => DeleteAsync(RedisKeys.MagicCodeVerifyFailKey(email));
}
