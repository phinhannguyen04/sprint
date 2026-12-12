namespace Devlane.Application.Auth;

/// <summary>Persistence contract implemented by <c>SessionStore</c> in Devlane.Infrastructure.</summary>
public interface ISessionStore
{
    /// <summary>Lưu một phiên đăng nhập mới có thời hạn cho người dùng.</summary>
    Task CreateAsync(string key, Guid userId, CancellationToken ct = default);

    /// <summary>Lấy id người dùng của phiên còn hạn, hoặc null nếu không có.</summary>
    Task<Guid?> GetUserIdAsync(string key, CancellationToken ct = default);

    /// <summary>Xoá phiên đăng nhập theo khoá.</summary>
    Task DeleteAsync(string key, CancellationToken ct = default);
}
