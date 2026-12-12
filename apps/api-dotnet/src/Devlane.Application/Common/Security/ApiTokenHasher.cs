using System.Security.Cryptography;
using System.Text;

namespace Devlane.Application.Common.Security;

/// <summary>API tokens are stored only as their SHA-256 hex hash.</summary>
public static class ApiTokenHasher
{
    public static string HashToken(string plain) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(plain))).ToLowerInvariant();
}
