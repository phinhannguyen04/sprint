using Devlane.Domain.Users;

namespace Devlane.Application.Users;

/// <summary>Persistence contract implemented by <c>UserStore</c> in Devlane.Infrastructure.</summary>
public interface IUserStore
{
    /// <summary>Lấy người dùng theo id.</summary>
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lấy người dùng theo email.</summary>
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);

    /// <summary>Đếm số người dùng.</summary>
    Task<int> CountAsync(CancellationToken ct = default);
}
