namespace Devlane.Application.Caching;

/// <summary>
/// Optional Redis. When Redis is unreachable the registered instance is <see cref="NullRedisService"/> (Enabled=false):
/// reads return null/0, writes are no-ops and <c>Allow</c> returns true (fail open), exactly like Go's nil *redis.Client.
/// Real implementation also swallows nothing: callers that must fail open should catch (see RateLimit).
/// </summary>
public interface IRedisService
{
    bool Enabled { get; }
    /// <summary>Đọc giá trị dạng chuỗi của một khoá, null nếu không có.</summary>
    Task<string?> GetAsync(string key);
    /// <summary>Ghi giá trị cho một khoá kèm thời gian sống.</summary>
    Task SetAsync(string key, string value, TimeSpan? ttl = null);
    /// <summary>Xoá một hoặc nhiều khoá.</summary>
    Task DeleteAsync(params string[] keys);
    /// <summary>Kiểm tra khoá có tồn tại hay không.</summary>
    Task<bool> ExistsAsync(string key);

    /// <summary>Đọc một đối tượng đã cache, trả về mặc định nếu không có.</summary>
    Task<T?> CacheGetAsync<T>(string key);
    /// <summary>Lưu một đối tượng vào cache kèm thời gian sống.</summary>
    Task CacheSetAsync<T>(string key, T value, TimeSpan ttl);

    /// <summary>Thử giành khoá phân tán; trả về true nếu giành được.</summary>
    Task<bool> AcquireLockAsync(string lockId, TimeSpan? expire = null);
    /// <summary>Nhả khoá phân tán đã giành.</summary>
    Task ReleaseLockAsync(string lockId);

    /// <summary>Fixed-window counter: INCR, set TTL on first hit. Returns true while within limit.</summary>
    Task<bool> AllowAsync(string key, int limit, TimeSpan window);
    /// <summary>Peek a counter without incrementing (0 if unset).</summary>
    Task<long> CountAsync(string key);

    /// <summary>Lưu token magic link của một email kèm số lần thử.</summary>
    Task SetMagicLinkAsync(string email, string token, int attempt, TimeSpan? ttl = null);
    /// <summary>Đọc dữ liệu magic link của một email.</summary>
    Task<MagicLinkData?> GetMagicLinkAsync(string email);
    /// <summary>Xoá magic link của một email.</summary>
    Task DeleteMagicLinkAsync(string email);

    /// <summary>Lưu mã đăng nhập một lần của một email.</summary>
    Task SetMagicCodeLoginAsync(string email, MagicCodeLoginData data, TimeSpan? ttl = null);
    /// <summary>Đọc dữ liệu mã đăng nhập một lần của một email.</summary>
    Task<MagicCodeLoginData?> GetMagicCodeLoginAsync(string email);
    /// <summary>Xoá mã đăng nhập một lần của một email.</summary>
    Task DeleteMagicCodeLoginAsync(string email);
    /// <summary>Tăng số lần nhập sai mã đăng nhập của một email.</summary>
    Task BumpMagicCodeLoginFailedAttemptAsync(string email);

    /// <summary>Lưu nguồn gốc (origin) của request gắn với một đối tượng.</summary>
    Task SetRequestOriginAsync(string entityId, string origin, TimeSpan? ttl = null);
    /// <summary>Đọc nguồn gốc request đã lưu của một đối tượng.</summary>
    Task<string> GetRequestOriginAsync(string entityId);

    /// <summary>Đọc số lần xác minh mã thất bại của một email.</summary>
    Task<long> MagicCodeVerifyFailCountAsync(string email);
    /// <summary>Tăng bộ đếm xác minh mã thất bại của một email.</summary>
    Task BumpMagicCodeVerifyFailAsync(string email);
    /// <summary>Đặt lại bộ đếm xác minh mã thất bại của một email.</summary>
    Task ResetMagicCodeVerifyFailAsync(string email);
}
