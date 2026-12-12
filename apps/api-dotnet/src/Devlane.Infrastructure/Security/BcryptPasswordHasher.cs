using Devlane.Application.Common.Interfaces;

namespace Devlane.Infrastructure.Security;

public sealed class BcryptPasswordHasher : IPasswordHasher
{
    private const int Cost = 12;
    /// <inheritdoc />
    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, Cost);
    /// <inheritdoc />
    public bool Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);
}
