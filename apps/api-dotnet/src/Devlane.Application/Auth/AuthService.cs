using System.Security.Cryptography;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Users;
using Devlane.Domain.Users;

namespace Devlane.Application.Auth;

/// <summary>Port of auth.Service (sign-in / sign-out / session lookup). Hashing goes through <see cref="IPasswordHasher"/>.</summary>
public sealed class AuthService(IUserStore users, ISessionStore sessions, IPasswordHasher hasher)
{
    private readonly string _dummyHash = hasher.Hash("timing-safe-dummy");

    public async Task<(string SessionKey, User User)> SignInAsync(string email, string password, CancellationToken ct)
    {
        var u = await users.GetByEmailAsync(email.Trim().ToLowerInvariant(), ct);
        if (u is null)
        {
            hasher.Verify(password, _dummyHash); // timing-safe: no user enumeration
            throw new InvalidCredentialsException();
        }
        if (!u.IsActive) throw new UserDeactivatedException();
        if (!hasher.Verify(password, u.Password)) throw new InvalidCredentialsException();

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
