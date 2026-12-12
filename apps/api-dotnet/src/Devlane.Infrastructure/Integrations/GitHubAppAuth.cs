using System.Security.Cryptography;
using System.Text;

namespace Devlane.Infrastructure.Integrations;

public sealed class GitHubAppAuth
{
    public long AppId { get; }
    private readonly RSA _key;

    /// <summary>Khởi tạo thông tin xác thực GitHub App với app id và khoá riêng.</summary>
    private GitHubAppAuth(long appId, RSA key)
    {
        AppId = appId;
        _key = key;
    }

    /// <summary>Accepts RSA PKCS#1 ("BEGIN RSA PRIVATE KEY") or PKCS#8 PEM.</summary>
    public static GitHubAppAuth Create(long appId, string privateKeyPem)
    {
        if (appId <= 0)
        {
            throw new ArgumentException("github: app id must be > 0");
        }
        if (string.IsNullOrWhiteSpace(privateKeyPem))
        {
            throw new ArgumentException("github: private key is empty");
        }
        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(privateKeyPem.Trim());
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException)
        {
            rsa.Dispose();
            throw new ArgumentException("github: invalid PEM block");
        }
        return new GitHubAppAuth(appId, rsa);
    }

    /// <summary>Mã hoá Base64 dạng URL, không có ký tự đệm.</summary>
    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Short-lived RS256 JWT (iat backdated 60s, exp +9min).</summary>
    public string Jwt(DateTime now)
    {
        var iat = new DateTimeOffset(now.AddSeconds(-60)).ToUnixTimeSeconds();
        var exp = new DateTimeOffset(now.AddMinutes(9)).ToUnixTimeSeconds();
        var header = B64(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
        var claims = B64(Encoding.UTF8.GetBytes($"{{\"iat\":{iat},\"exp\":{exp},\"iss\":{AppId}}}"));
        var signing = header + "." + claims;
        var sig = _key.SignData(Encoding.UTF8.GetBytes(signing), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return signing + "." + B64(sig);
    }
}
