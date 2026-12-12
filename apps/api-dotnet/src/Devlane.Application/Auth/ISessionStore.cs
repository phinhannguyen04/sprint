namespace Devlane.Application.Auth;

/// <summary>Persistence contract implemented by <c>SessionStore</c> in Devlane.Infrastructure.</summary>
public interface ISessionStore
{
    Task CreateAsync(string key, Guid userId, CancellationToken ct = default);

    Task<Guid?> GetUserIdAsync(string key, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);
}
