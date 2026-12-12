namespace Devlane.Application.Common.Interfaces;

/// <summary>Password hashing. Hashes must stay bcrypt-compatible with existing accounts.</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}
