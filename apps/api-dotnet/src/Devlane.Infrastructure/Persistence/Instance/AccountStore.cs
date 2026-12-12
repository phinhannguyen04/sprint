using Dapper;
using Devlane.Application.Instance;
using Devlane.Domain.Users;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Instance;

/// <summary>
/// Additive user-account persistence (writes the shared UserStore does not have yet): create/update users, sessions by
/// user, notification preferences, email-change requests, workspace membership insert, activity feed reads.
/// </summary>
public sealed class AccountStore(IDbConnectionFactory db) : IAccountStore
{
    /// <inheritdoc />
    public async Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM users WHERE username = :username AND deleted_at IS NULL", new { username }) > 0;
    }

    /// <summary>Inserts a user; throws <see cref="DuplicateUserException"/> on a unique violation (ORA-00001).</summary>
    public async Task<Guid> CreateUserAsync(string username, string email, string passwordHash, string? first, string? last,
        string? display, bool passwordAutoset, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var id = Guid.NewGuid();
        try
        {
            await c.ExecuteAsync(
                @"INSERT INTO users (id, password, username, email, first_name, last_name, display_name, is_active, is_password_autoset)
                  VALUES (:id, :pw, :username, :email, :fn, :ln, :display, 1, :auto)",
                new { id = id.ToString(), pw = passwordHash, username, email, fn = N(first), ln = N(last), display = N(display), auto = passwordAutoset ? 1 : 0 });
        }
        catch (OracleException e) when (e.Number == 1)
        {
            throw new DuplicateUserException();
        }
        return id;
    }

    /// <summary>Full-row update equivalent of GORM Save for the mutable profile/account columns.</summary>
    public async Task UpdateUserAsync(User u, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        try
        {
            await c.ExecuteAsync(
                @"UPDATE users SET password = :pw, username = :username, email = :email, first_name = :fn, last_name = :ln,
                    display_name = :display, avatar = :avatar, cover_image = :cover, is_active = :active, is_onboarded = :onb,
                    is_password_autoset = :auto, user_timezone = :tz, updated_at = :now WHERE id = :id",
                new
                {
                    pw = u.Password,
                    username = u.Username,
                    email = N(u.Email),
                    fn = N(u.FirstName),
                    ln = N(u.LastName),
                    display = N(u.DisplayName),
                    avatar = N(u.Avatar),
                    cover = N(u.CoverImage),
                    active = u.IsActive ? 1 : 0,
                    onb = u.IsOnboarded ? 1 : 0,
                    auto = u.IsPasswordAutoset ? 1 : 0,
                    tz = u.UserTimezone,
                    now = DateTime.UtcNow,
                    id = u.Id.ToString(),
                });
        }
        catch (OracleException e) when (e.Number == 1)
        {
            throw new DuplicateUserException();
        }
    }

    /// <inheritdoc />
    public async Task DeleteSessionsByUserAsync(Guid userId, string? exceptKey, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            "DELETE FROM sessions WHERE JSON_VALUE(session_data, '$.user_id') = :usr AND (:keep IS NULL OR session_key <> :keep)",
            new { usr = userId.ToString(), keep = string.IsNullOrEmpty(exceptKey) ? null : exceptKey });
    }

    /// <inheritdoc />
    public async Task AddWorkspaceMemberAsync(Guid workspaceId, Guid userId, int role, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            "INSERT INTO workspace_members (id, workspace_id, member_id, role) VALUES (:id, :ws, :m, :rl)",
            new { id = Guid.NewGuid().ToString(), ws = workspaceId.ToString(), m = userId.ToString(), rl = role });
    }

    // ---- notification preferences (account scope: workspace_id / project_id NULL) ----
    private const string PrefCols = @"property_change, state_change, comment_enabled, mention, issue_completed,
        email_property_change, email_state_change, email_comment, email_mention, email_issue_completed";

    /// <inheritdoc />
    public async Task<NotificationPreference?> GetGlobalPrefAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<NotificationPreference>(
            $@"SELECT {PrefCols} FROM user_notification_preferences
               WHERE user_id = :usr AND workspace_id IS NULL AND project_id IS NULL", new { usr = userId.ToString() });
    }

    /// <inheritdoc />
    public async Task UpsertGlobalPrefAsync(Guid userId, NotificationPreference p, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var args = new
        {
            usr = userId.ToString(),
            now = DateTime.UtcNow,
            a = p.PropertyChange ? 1 : 0,
            b = p.StateChange ? 1 : 0,
            cm = p.CommentEnabled ? 1 : 0,
            d = p.Mention ? 1 : 0,
            e = p.IssueCompleted ? 1 : 0,
            ea = p.EmailPropertyChange ? 1 : 0,
            eb = p.EmailStateChange ? 1 : 0,
            ec = p.EmailComment ? 1 : 0,
            ed = p.EmailMention ? 1 : 0,
            ee = p.EmailIssueCompleted ? 1 : 0,
        };
        var n = await c.ExecuteAsync(
            @"UPDATE user_notification_preferences SET property_change = :a, state_change = :b, comment_enabled = :cm, mention = :d,
                issue_completed = :e, email_property_change = :ea, email_state_change = :eb, email_comment = :ec,
                email_mention = :ed, email_issue_completed = :ee, updated_at = :now
              WHERE user_id = :usr AND workspace_id IS NULL AND project_id IS NULL", args);
        if (n == 0)
        {
            await c.ExecuteAsync(
                @"INSERT INTO user_notification_preferences (id, user_id, property_change, state_change, comment_enabled, mention,
                    issue_completed, email_property_change, email_state_change, email_comment, email_mention, email_issue_completed)
                  VALUES (:id, :usr, :a, :b, :cm, :d, :e, :ea, :eb, :ec, :ed, :ee)",
                new { id = Guid.NewGuid().ToString(), args.usr, args.a, args.b, args.cm, args.d, args.e, args.ea, args.eb, args.ec, args.ed, args.ee });
        }
    }

    // ---- email change requests ----
    /// <inheritdoc />
    public async Task<EmailChangeRequest?> GetEmailChangeAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<EmailChangeRequest>(
            "SELECT new_email, code_hash, attempts, expires_at FROM email_change_requests WHERE user_id = :usr", new { usr = userId.ToString() });
    }

    /// <inheritdoc />
    public async Task UpsertEmailChangeAsync(Guid userId, string newEmail, string codeHash, DateTime expiresAt, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var n = await c.ExecuteAsync(
            @"UPDATE email_change_requests SET new_email = :e, code_hash = :h, attempts = 0, expires_at = :x, updated_at = :now
              WHERE user_id = :usr", new { e = newEmail, h = codeHash, x = expiresAt, now = DateTime.UtcNow, usr = userId.ToString() });
        if (n == 0)
        {
            await c.ExecuteAsync(
                "INSERT INTO email_change_requests (id, user_id, new_email, code_hash, attempts, expires_at) VALUES (:id, :usr, :e, :h, 0, :x)",
                new { id = Guid.NewGuid().ToString(), usr = userId.ToString(), e = newEmail, h = codeHash, x = expiresAt });
        }
    }

    /// <inheritdoc />
    public async Task<int> IncrementEmailChangeAttemptsAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE email_change_requests SET attempts = attempts + 1, updated_at = :now WHERE user_id = :usr",
            new { now = DateTime.UtcNow, usr = userId.ToString() });
        return await c.ExecuteScalarAsync<int>("SELECT attempts FROM email_change_requests WHERE user_id = :usr", new { usr = userId.ToString() });
    }

    /// <inheritdoc />
    public async Task DeleteEmailChangeAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM email_change_requests WHERE user_id = :usr", new { usr = userId.ToString() });
    }

    // ---- activity feed (tables owned by the issues feature; tolerate them being absent / differently shaped) ----
    /// <inheritdoc />
    public Task<IReadOnlyList<IDictionary<string, object?>>> ListRecentCommentRowsAsync(string userId, CancellationToken ct = default) =>
        TryQueryAsync("SELECT * FROM issue_comments WHERE created_by_id = :usr AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST 50 ROWS ONLY",
            new { usr = userId }, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<IDictionary<string, object?>>> ListRecentActivityRowsAsync(string userId, CancellationToken ct = default) =>
        TryQueryAsync("SELECT * FROM issue_activities WHERE actor_id = :usr AND deleted_at IS NULL ORDER BY created_at DESC FETCH FIRST 50 ROWS ONLY",
            new { usr = userId }, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<IDictionary<string, object?>>> ListIssueNameRowsAsync(IReadOnlyList<string> issueIds, CancellationToken ct = default) =>
        TryQueryAsync("SELECT id, name FROM issues WHERE id IN :ids", new { ids = issueIds }, ct);

    /// <summary>Chạy truy vấn trả về các dòng dạng dictionary, lỗi thì trả về rỗng.</summary>
    private async Task<IReadOnlyList<IDictionary<string, object?>>> TryQueryAsync(string sql, object args, CancellationToken ct = default)
    {
        try
        {
            using var c = await db.OpenAsync(ct);
            var rows = await c.QueryAsync(sql, args);
            return rows.Select(r => (IDictionary<string, object?>)new Dictionary<string, object?>(
                (IDictionary<string, object?>)r, StringComparer.OrdinalIgnoreCase)).ToList();
        }
        catch (OracleException)
        {
            return [];
        }
    }

    /// <summary>Chuyển chuỗi rỗng thành null.</summary>
    private static string? N(string? s) => string.IsNullOrEmpty(s) ? null : s;
}
