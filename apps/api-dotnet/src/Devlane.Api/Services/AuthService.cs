using System.Security.Cryptography;
using Devlane.Api.Models;
using Devlane.Api.Stores;

namespace Devlane.Api.Services;

public sealed class InvalidCredentialsException : Exception;
public sealed class UserDeactivatedException : Exception;

/// <summary>Port of auth.Service (sign-in / sign-out / session lookup). bcrypt cost 12 keeps existing hashes valid.</summary>
public sealed class AuthService(UserStore users, SessionStore sessions)
{
    private const int BcryptCost = 12;
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("timing-safe-dummy", BcryptCost);

    public async Task<(string SessionKey, User User)> SignInAsync(string email, string password, CancellationToken ct)
    {
        var u = await users.GetByEmailAsync(email.Trim().ToLowerInvariant(), ct);
        if (u is null)
        {
            BCrypt.Net.BCrypt.Verify(password, DummyHash); // timing-safe: no user enumeration
            throw new InvalidCredentialsException();
        }
        if (!u.IsActive) throw new UserDeactivatedException();
        if (!BCrypt.Net.BCrypt.Verify(password, u.Password)) throw new InvalidCredentialsException();

        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
        await sessions.CreateAsync(key, u.Id, ct);
        return (key, u);
    }

    public Task SignOutAsync(string sessionKey, CancellationToken ct) => sessions.DeleteAsync(sessionKey, ct);

    public async Task<User?> UserFromSessionAsync(string key, CancellationToken ct)
    {
        if (key == "") return null;
        var id = await sessions.GetUserIdAsync(key, ct);
        if (id is null) return null;
        var u = await users.GetByIdAsync(id.Value, ct);
        if (u is null) return null;
        if (!u.IsActive) { await sessions.DeleteAsync(key, ct); return null; }
        return u;
    }
}
