using System.Security.Cryptography;
using System.Text;

namespace Devlane.Application.Common.Security;

/// <summary>API tokens are stored only as their SHA-256 hex hash.</summary>
public static class ApiTokenHasher
{
    /// <summary>Băm API token bằng SHA-256 để chỉ lưu chuỗi băm.</summary>
    public static string HashToken(string plain) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(plain))).ToLowerInvariant();
}
