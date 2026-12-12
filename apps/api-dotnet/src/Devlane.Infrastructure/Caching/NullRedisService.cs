using Devlane.Application.Caching;

namespace Devlane.Infrastructure.Caching;

public sealed class NullRedisService : IRedisService
{
    public bool Enabled => false;
    /// <inheritdoc />
    public Task<string?> GetAsync(string key) => Task.FromResult<string?>(null);
    /// <inheritdoc />
    public Task SetAsync(string key, string value, TimeSpan? ttl = null) => Task.CompletedTask;
    /// <inheritdoc />
    public Task DeleteAsync(params string[] keys) => Task.CompletedTask;
    /// <inheritdoc />
    public Task<bool> ExistsAsync(string key) => Task.FromResult(false);
    /// <inheritdoc />
    public Task<T?> CacheGetAsync<T>(string key) => Task.FromResult<T?>(default);
    /// <inheritdoc />
    public Task CacheSetAsync<T>(string key, T value, TimeSpan ttl) => Task.CompletedTask;
    /// <inheritdoc />
    public Task<bool> AcquireLockAsync(string lockId, TimeSpan? expire = null) => Task.FromResult(true);
    /// <inheritdoc />
    public Task ReleaseLockAsync(string lockId) => Task.CompletedTask;
    /// <inheritdoc />
    public Task<bool> AllowAsync(string key, int limit, TimeSpan window) => Task.FromResult(true);
    /// <inheritdoc />
    public Task<long> CountAsync(string key) => Task.FromResult(0L);
    /// <inheritdoc />
    public Task SetMagicLinkAsync(string email, string token, int attempt, TimeSpan? ttl = null) => Task.CompletedTask;
    /// <inheritdoc />
    public Task<MagicLinkData?> GetMagicLinkAsync(string email) => Task.FromResult<MagicLinkData?>(null);
    /// <inheritdoc />
    public Task DeleteMagicLinkAsync(string email) => Task.CompletedTask;
    /// <inheritdoc />
    public Task SetMagicCodeLoginAsync(string email, MagicCodeLoginData data, TimeSpan? ttl = null) => Task.CompletedTask;
    /// <inheritdoc />
    public Task<MagicCodeLoginData?> GetMagicCodeLoginAsync(string email) => Task.FromResult<MagicCodeLoginData?>(null);
    /// <inheritdoc />
    public Task DeleteMagicCodeLoginAsync(string email) => Task.CompletedTask;
    /// <inheritdoc />
    public Task BumpMagicCodeLoginFailedAttemptAsync(string email) => Task.CompletedTask;
    /// <inheritdoc />
    public Task SetRequestOriginAsync(string entityId, string origin, TimeSpan? ttl = null) => Task.CompletedTask;
    /// <inheritdoc />
    public Task<string> GetRequestOriginAsync(string entityId) => Task.FromResult("");
    /// <inheritdoc />
    public Task<long> MagicCodeVerifyFailCountAsync(string email) => Task.FromResult(0L);
    /// <inheritdoc />
    public Task BumpMagicCodeVerifyFailAsync(string email) => Task.CompletedTask;
    /// <inheritdoc />
    public Task ResetMagicCodeVerifyFailAsync(string email) => Task.CompletedTask;
}
