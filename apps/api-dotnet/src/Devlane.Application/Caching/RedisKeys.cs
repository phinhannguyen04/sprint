using System.Security.Cryptography;
using System.Text;

namespace Devlane.Application.Caching;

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

    /// <summary>Tạo khoá Redis lưu mã đăng nhập của một email.</summary>
    public static string LoginCodeKey(string email) => PrefixMagicCodeLogin + email.Trim().ToLowerInvariant();

    /// <summary>Tạo khoá Redis đếm số lần xác minh sai, dùng hàm băm của email.</summary>
    public static string MagicCodeVerifyFailKey(string email)
    {
        var sum = SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()));
        return PrefixMagicCodeVerifyFail + Convert.ToHexString(sum).ToLowerInvariant();
    }
}
