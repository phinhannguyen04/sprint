using Devlane.Application.Caching;

namespace Devlane.Infrastructure.Caching;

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
