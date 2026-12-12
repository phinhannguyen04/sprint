using Devlane.Domain.Users;

namespace Devlane.Application.Instance;

/// <summary>Persistence contract implemented by <c>AccountStore</c> in Devlane.Infrastructure.</summary>
public interface IAccountStore
{
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default);

    /// <summary>Inserts a user; throws <see cref="DuplicateUserException"/> on a unique violation (ORA-00001).</summary>
    Task<Guid> CreateUserAsync(string username, string email, string passwordHash, string? first, string? last, string? display, bool passwordAutoset, CancellationToken ct = default);

    /// <summary>Full-row update equivalent of GORM Save for the mutable profile/account columns.</summary>
    Task UpdateUserAsync(User u, CancellationToken ct = default);

    Task DeleteSessionsByUserAsync(Guid userId, string? exceptKey, CancellationToken ct = default);

    Task AddWorkspaceMemberAsync(Guid workspaceId, Guid userId, int role, CancellationToken ct = default);

    Task<NotificationPreference?> GetGlobalPrefAsync(Guid userId, CancellationToken ct = default);

    Task UpsertGlobalPrefAsync(Guid userId, NotificationPreference p, CancellationToken ct = default);

    Task<EmailChangeRequest?> GetEmailChangeAsync(Guid userId, CancellationToken ct = default);

    Task UpsertEmailChangeAsync(Guid userId, string newEmail, string codeHash, DateTime expiresAt, CancellationToken ct = default);

    Task<int> IncrementEmailChangeAttemptsAsync(Guid userId, CancellationToken ct = default);

    Task DeleteEmailChangeAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<IDictionary<string, object?>>> ListRecentCommentRowsAsync(string userId, CancellationToken ct = default);

    Task<IReadOnlyList<IDictionary<string, object?>>> ListRecentActivityRowsAsync(string userId, CancellationToken ct = default);

    Task<IReadOnlyList<IDictionary<string, object?>>> ListIssueNameRowsAsync(IReadOnlyList<string> issueIds, CancellationToken ct = default);
}
