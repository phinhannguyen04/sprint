using System.Security.Cryptography;
using System.Text;

namespace Devlane.Application.Integrations.GitHub;

public static class GitHubSignature
{
    /// <summary>Null on success, otherwise the failure reason. An empty secret never validates.</summary>
    public static string? Verify(string secret, byte[] payload, string? header)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return "github: webhook secret is not configured";
        }
        if (string.IsNullOrEmpty(header))
        {
            return "github: missing X-Hub-Signature-256 header";
        }
        const string prefix = "sha256=";
        if (!header.StartsWith(prefix, StringComparison.Ordinal))
        {
            return "github: signature header missing sha256= prefix";
        }
        byte[] want;
        try
        {
            want = Convert.FromHexString(header[prefix.Length..]);
        }
        catch (FormatException)
        {
            return "github: signature header is not valid hex";
        }
        var got = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload);
        return CryptographicOperations.FixedTimeEquals(want, got) ? null : "github: signature mismatch";
    }
}
