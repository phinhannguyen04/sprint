using Devlane.Domain.Users;

namespace Devlane.Application.Instance;

/// <summary>Persistence contract implemented by <c>AccountStore</c> in Devlane.Infrastructure.</summary>
public interface IAccountStore
{
    /// <summary>Kiểm tra username đã được sử dụng hay chưa.</summary>
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default);

    /// <summary>Inserts a user; throws <see cref="DuplicateUserException"/> on a unique violation (ORA-00001).</summary>
    Task<Guid> CreateUserAsync(string username, string email, string passwordHash, string? first, string? last, string? display, bool passwordAutoset, CancellationToken ct = default);

    /// <summary>Full-row update equivalent of GORM Save for the mutable profile/account columns.</summary>
    Task UpdateUserAsync(User u, CancellationToken ct = default);

    /// <summary>Xoá mọi phiên đăng nhập của người dùng, có thể giữ lại một phiên.</summary>
    Task DeleteSessionsByUserAsync(Guid userId, string? exceptKey, CancellationToken ct = default);

    /// <summary>Thêm người dùng vào workspace với vai trò cho trước.</summary>
    Task AddWorkspaceMemberAsync(Guid workspaceId, Guid userId, int role, CancellationToken ct = default);

    /// <summary>Lấy tuỳ chọn thông báo chung của người dùng.</summary>
    Task<NotificationPreference?> GetGlobalPrefAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Tạo hoặc cập nhật tuỳ chọn thông báo chung của người dùng.</summary>
    Task UpsertGlobalPrefAsync(Guid userId, NotificationPreference p, CancellationToken ct = default);

    /// <summary>Lấy yêu cầu đổi email đang chờ của người dùng.</summary>
    Task<EmailChangeRequest?> GetEmailChangeAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Tạo hoặc thay yêu cầu đổi email của người dùng.</summary>
    Task UpsertEmailChangeAsync(Guid userId, string newEmail, string codeHash, DateTime expiresAt, CancellationToken ct = default);

    /// <summary>Tăng và trả về số lần nhập sai mã đổi email.</summary>
    Task<int> IncrementEmailChangeAttemptsAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Xoá yêu cầu đổi email của người dùng.</summary>
    Task DeleteEmailChangeAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Lấy các bình luận gần đây của người dùng.</summary>
    Task<IReadOnlyList<IDictionary<string, object?>>> ListRecentCommentRowsAsync(string userId, CancellationToken ct = default);

    /// <summary>Lấy các hoạt động gần đây của người dùng.</summary>
    Task<IReadOnlyList<IDictionary<string, object?>>> ListRecentActivityRowsAsync(string userId, CancellationToken ct = default);

    /// <summary>Lấy tên của các issue theo danh sách id.</summary>
    Task<IReadOnlyList<IDictionary<string, object?>>> ListIssueNameRowsAsync(IReadOnlyList<string> issueIds, CancellationToken ct = default);
}
