using Devlane.Application.Common.Security;

namespace Devlane.Api.Tests;

/// <summary>Values below were produced by the Go service (internal/crypto, x/crypto/bcrypt) to prove wire compatibility.</summary>
public class GoCompatTests
{
    private const string GoEncrypted = "enc:z0fQ+c2RcZ3mdzTy87Dv/VyFxq3zX61jCmcqoIdy3qDuDWncfQWRZ5oY9o2i";
    private const string GoBcrypt = "$2a$12$Dh6wWwvkrUDF.DM/TXLzeulJgrjiAgwvU0DjN6x1ONjWoTKN8S50y";

    /// <summary>Kiểm tra giải mã được giá trị do bản Go mã hoá.</summary>
    [Fact]
    public void Decrypts_value_encrypted_by_go()
    {
        Environment.SetEnvironmentVariable("INSTANCE_ENCRYPTION_KEY", "test-key-0123456789abcdef");
        Assert.Equal("smtp-secret-ünï", InstanceCrypto.Decrypt(GoEncrypted));
    }

    /// <summary>Kiểm tra mã hoá rồi giải mã ra đúng giá trị và có tiền tố.</summary>
    [Fact]
    public void Encrypt_roundtrips_and_has_prefix()
    {
        Environment.SetEnvironmentVariable("INSTANCE_ENCRYPTION_KEY", "test-key-0123456789abcdef");
        var enc = InstanceCrypto.Encrypt("hello");
        Assert.StartsWith("enc:", enc);
        Assert.Equal("hello", InstanceCrypto.Decrypt(enc));
    }

    /// <summary>Kiểm tra chuỗi thường không bị thay đổi khi giải mã.</summary>
    [Fact]
    public void Plain_values_pass_through_decrypt()
        => Assert.Equal("plain", InstanceCrypto.Decrypt("plain"));

    /// <summary>Kiểm tra xác minh được chuỗi băm bcrypt do bản Go tạo.</summary>
    [Fact]
    public void Verifies_bcrypt_hash_created_by_go()
    {
        Assert.True(BCrypt.Net.BCrypt.Verify("S3cur3!Pass", GoBcrypt));
        Assert.False(BCrypt.Net.BCrypt.Verify("wrong", GoBcrypt));
    }
}
