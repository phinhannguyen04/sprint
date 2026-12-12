namespace Devlane.Application.Common.Interfaces;

/// <summary>Password hashing. Hashes must stay bcrypt-compatible with existing accounts.</summary>
public interface IPasswordHasher
{
    /// <summary>Băm mật khẩu trước khi lưu.</summary>
    string Hash(string password);
    /// <summary>Kiểm tra mật khẩu có khớp với chuỗi băm không.</summary>
    bool Verify(string password, string hash);
}
