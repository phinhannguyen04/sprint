using System.Security.Cryptography;
using System.Text;

namespace Devlane.Application.Common.Security;

/// <summary>
/// Wire-compatible with Go crypto.Encrypt: "enc:" + base64(nonce[12] | ciphertext | tag[16]), AES-256-GCM,
/// key = SHA-256(INSTANCE_ENCRYPTION_KEY). Values written by the Go service decrypt here and vice versa.
/// </summary>
public static class InstanceCrypto
{
    private const string Prefix = "enc:";

    private static byte[]? Key()
    {
        var s = Environment.GetEnvironmentVariable("INSTANCE_ENCRYPTION_KEY");
        return string.IsNullOrEmpty(s) ? null : SHA256.HashData(Encoding.UTF8.GetBytes(s));
    }

    public static string Encrypt(string plaintext)
    {
        var key = Key();
        if (key is null || plaintext == "") return plaintext;
        var nonce = RandomNumberGenerator.GetBytes(12);
        var data = Encoding.UTF8.GetBytes(plaintext);
        var ct = new byte[data.Length];
        var tag = new byte[16];
        using var gcm = new AesGcm(key, 16);
        gcm.Encrypt(nonce, data, ct, tag);
        return Prefix + Convert.ToBase64String([.. nonce, .. ct, .. tag]);
    }

    public static string Decrypt(string value)
    {
        if (value == "" || !value.StartsWith(Prefix, StringComparison.Ordinal)) return value;
        var key = Key() ?? throw new InvalidOperationException("INSTANCE_ENCRYPTION_KEY is not set but this value is encrypted");
        var raw = Convert.FromBase64String(value[Prefix.Length..]);
        if (raw.Length < 12 + 16) throw new CryptographicException("ciphertext too short");
        var nonce = raw[..12];
        var tag = raw[^16..];
        var ct = raw[12..^16];
        var plain = new byte[ct.Length];
        using var gcm = new AesGcm(key, 16);
        gcm.Decrypt(nonce, ct, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
