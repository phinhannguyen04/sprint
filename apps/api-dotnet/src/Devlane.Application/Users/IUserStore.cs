using Devlane.Domain.Users;

namespace Devlane.Application.Users;

/// <summary>Persistence contract implemented by <c>UserStore</c> in Devlane.Infrastructure.</summary>
public interface IUserStore
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);

    Task<int> CountAsync(CancellationToken ct = default);
}
