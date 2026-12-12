using System.Text.Json.Nodes;
using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Models;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Features.Instance;

public sealed class InstanceAdminRow
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public int Role { get; set; }
    public bool IsVerified { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UserEmail { get; set; }
    public string? UserDisplayName { get; set; }

    /// <summary>Go json shape: user_email / user_display_name are omitempty.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["user_id"] = UserId, ["role"] = Role, ["is_verified"] = IsVerified,
            ["created_at"] = CreatedAt, ["updated_at"] = UpdatedAt,
        };
        if (UserEmail is not null) d["user_email"] = UserEmail;
        if (!string.IsNullOrEmpty(UserDisplayName)) d["user_display_name"] = UserDisplayName;
        return d;
    }
}

public sealed class NotificationPreference
{
    public bool PropertyChange { get; set; } = true;
    public bool StateChange { get; set; } = true;
    public bool CommentEnabled { get; set; } = true;
    public bool Mention { get; set; } = true;
    public bool IssueCompleted { get; set; } = true;
    public bool EmailPropertyChange { get; set; } = true;
    public bool EmailStateChange { get; set; } = true;
    public bool EmailComment { get; set; } = true;
    public bool EmailMention { get; set; } = true;
    public bool EmailIssueCompleted { get; set; } = true;

    public object ToJson() => new Dictionary<string, bool>
    {
        ["property_change"] = PropertyChange, ["state_change"] = StateChange, ["comment"] = CommentEnabled, ["mention"] = Mention,
        ["issue_completed"] = IssueCompleted, ["email_property_change"] = EmailPropertyChange,
        ["email_state_change"] = EmailStateChange, ["email_comment"] = EmailComment, ["email_mention"] = EmailMention,
        ["email_issue_completed"] = EmailIssueCompleted,
    };
}

public sealed class EmailChangeRequest
{
    public string NewEmail { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public int Attempts { get; set; }
    public DateTime ExpiresAt { get; set; }
}

public sealed class LastAdminException : Exception;
public sealed class SettingRow { public string K { get; set; } = ""; public string? V { get; set; } }

/// <summary>Port of store.InstanceSettingStore. Values are JSON objects held in a CLOB.</summary>
public sealed class InstanceSettingStore(IDbConnectionFactory db)
{
    public async Task<JsonObject?> GetAsync(string key, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var s = await c.QuerySingleOrDefaultAsync<string>(
            "SELECT setting_value FROM instance_settings WHERE setting_key = :k", new { k = key });
        return Parse(s);
    }

    public async Task<Dictionary<string, JsonObject>> GetAllAsync(CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<SettingRow>("SELECT setting_key AS k, setting_value AS v FROM instance_settings");
        return rows.ToDictionary(r => r.K, r => Parse(r.V) ?? new JsonObject());
    }

    public async Task UpsertAsync(string key, JsonObject value, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var json = value.ToJsonString();
        var n = await c.ExecuteAsync(
            "UPDATE instance_settings SET setting_value = :v, updated_at = :now WHERE setting_key = :k",
            new { v = json, now = DateTime.UtcNow, k = key });
        if (n == 0)
            await c.ExecuteAsync("INSERT INTO instance_settings (setting_key, setting_value) VALUES (:k, :v)", new { k = key, v = json });
    }

    private static JsonObject? Parse(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        try { return JsonNode.Parse(s) as JsonObject; } catch { return null; }
    }
}

/// <summary>Port of store.InstanceAdminStore (soft delete via deleted_at).</summary>
public sealed class InstanceAdminStore(IDbConnectionFactory db)
{
    public async Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM instance_admins WHERE user_id = :usr AND role >= :rl AND deleted_at IS NULL",
            new { usr = userId.ToString(), rl = (int)Roles.Admin }) > 0;
    }

    public async Task<InstanceAdminRow?> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<InstanceAdminRow>(
            @"SELECT id, user_id, role, is_verified, created_at, updated_at FROM instance_admins
              WHERE user_id = :usr AND deleted_at IS NULL", new { usr = userId.ToString() });
    }

    public async Task<InstanceAdminRow> CreateAsync(Guid userId, int role, bool verified, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var id = Guid.NewGuid().ToString();
        await c.ExecuteAsync(
            "INSERT INTO instance_admins (id, user_id, role, is_verified) VALUES (:id, :usr, :rl, :ver)",
            new { id, usr = userId.ToString(), rl = role, ver = verified ? 1 : 0 });
        return await c.QuerySingleAsync<InstanceAdminRow>(
            "SELECT id, user_id, role, is_verified, created_at, updated_at FROM instance_admins WHERE id = :id", new { id });
    }

    public async Task<IReadOnlyList<InstanceAdminRow>> ListAsync(CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<InstanceAdminRow>(
            @"SELECT a.id, a.user_id, a.role, a.is_verified, a.created_at, a.updated_at,
                     u.email AS user_email, u.display_name AS user_display_name
              FROM instance_admins a LEFT JOIN users u ON u.id = a.user_id
              WHERE a.deleted_at IS NULL ORDER BY a.created_at ASC");
        return rows.AsList();
    }

    /// <summary>Soft-deletes unless it would remove the last active admin (rows locked FOR UPDATE).</summary>
    public async Task DeleteIfNotLastAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var ids = (await c.QueryAsync<string>("SELECT id FROM instance_admins WHERE deleted_at IS NULL FOR UPDATE", transaction: tx)).AsList();
        if (ids.Count <= 1) { tx.Rollback(); throw new LastAdminException(); }
        await c.ExecuteAsync("UPDATE instance_admins SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, id = id.ToString() }, tx);
        tx.Commit();
    }
}

/// <summary>
/// Additive user-account persistence (writes the shared UserStore does not have yet): create/update users, sessions by
/// user, notification preferences, email-change requests, workspace membership insert, activity feed reads.
/// </summary>
public sealed class AccountStore(IDbConnectionFactory db)
{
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
        catch (OracleException e) when (e.Number == 1) { throw new DuplicateUserException(); }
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
                    pw = u.Password, username = u.Username, email = N(u.Email), fn = N(u.FirstName), ln = N(u.LastName),
                    display = N(u.DisplayName), avatar = N(u.Avatar), cover = N(u.CoverImage), active = u.IsActive ? 1 : 0,
                    onb = u.IsOnboarded ? 1 : 0, auto = u.IsPasswordAutoset ? 1 : 0, tz = u.UserTimezone, now = DateTime.UtcNow,
                    id = u.Id.ToString(),
                });
        }
        catch (OracleException e) when (e.Number == 1) { throw new DuplicateUserException(); }
    }

    public async Task DeleteSessionsByUserAsync(Guid userId, string? exceptKey, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            "DELETE FROM sessions WHERE JSON_VALUE(session_data, '$.user_id') = :usr AND (:keep IS NULL OR session_key <> :keep)",
            new { usr = userId.ToString(), keep = string.IsNullOrEmpty(exceptKey) ? null : exceptKey });
    }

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

    public async Task<NotificationPreference?> GetGlobalPrefAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<NotificationPreference>(
            $@"SELECT {PrefCols} FROM user_notification_preferences
               WHERE user_id = :usr AND workspace_id IS NULL AND project_id IS NULL", new { usr = userId.ToString() });
    }

    public async Task UpsertGlobalPrefAsync(Guid userId, NotificationPreference p, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var args = new
        {
            usr = userId.ToString(), now = DateTime.UtcNow,
            a = p.PropertyChange ? 1 : 0, b = p.StateChange ? 1 : 0, cm = p.CommentEnabled ? 1 : 0, d = p.Mention ? 1 : 0, e = p.IssueCompleted ? 1 : 0,
            ea = p.EmailPropertyChange ? 1 : 0, eb = p.EmailStateChange ? 1 : 0, ec = p.EmailComment ? 1 : 0,
            ed = p.EmailMention ? 1 : 0, ee = p.EmailIssueCompleted ? 1 : 0,
        };
        var n = await c.ExecuteAsync(
            @"UPDATE user_notification_preferences SET property_change = :a, state_change = :b, comment_enabled = :cm, mention = :d,
                issue_completed = :e, email_property_change = :ea, email_state_change = :eb, email_comment = :ec,
                email_mention = :ed, email_issue_completed = :ee, updated_at = :now
              WHERE user_id = :usr AND workspace_id IS NULL AND project_id IS NULL", args);
        if (n == 0)
            await c.ExecuteAsync(
                @"INSERT INTO user_notification_preferences (id, user_id, property_change, state_change, comment_enabled, mention,
                    issue_completed, email_property_change, email_state_change, email_comment, email_mention, email_issue_completed)
                  VALUES (:id, :usr, :a, :b, :cm, :d, :e, :ea, :eb, :ec, :ed, :ee)",
                new { id = Guid.NewGuid().ToString(), args.usr, args.a, args.b, args.cm, args.d, args.e, args.ea, args.eb, args.ec, args.ed, args.ee });
    }

    // ---- email change requests ----
    public async Task<EmailChangeRequest?> GetEmailChangeAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<EmailChangeRequest>(
            "SELECT new_email, code_hash, attempts, expires_at FROM email_change_requests WHERE user_id = :usr", new { usr = userId.ToString() });
    }

    public async Task UpsertEmailChangeAsync(Guid userId, string newEmail, string codeHash, DateTime expiresAt, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var n = await c.ExecuteAsync(
            @"UPDATE email_change_requests SET new_email = :e, code_hash = :h, attempts = 0, expires_at = :x, updated_at = :now
              WHERE user_id = :usr", new { e = newEmail, h = codeHash, x = expiresAt, now = DateTime.UtcNow, usr = userId.ToString() });
        if (n == 0)
            await c.ExecuteAsync(
                "INSERT INTO email_change_requests (id, user_id, new_email, code_hash, attempts, expires_at) VALUES (:id, :usr, :e, :h, 0, :x)",
                new { id = Guid.NewGuid().ToString(), usr = userId.ToString(), e = newEmail, h = codeHash, x = expiresAt });
    }

    public async Task<int> IncrementEmailChangeAttemptsAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE email_change_requests SET attempts = attempts + 1, updated_at = :now WHERE user_id = :usr",
            new { now = DateTime.UtcNow, usr = userId.ToString() });
        return await c.ExecuteScalarAsync<int>("SELECT attempts FROM email_change_requests WHERE user_id = :usr", new { usr = userId.ToString() });
    }

    public async Task DeleteEmailChangeAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM email_change_requests WHERE user_id = :usr", new { usr = userId.ToString() });
    }

    // ---- activity feed (tables owned by the issues feature; tolerate them being absent / differently shaped) ----
    public async Task<IReadOnlyList<IDictionary<string, object?>>> TryQueryAsync(string sql, object args, CancellationToken ct = default)
    {
        try
        {
            using var c = await db.OpenAsync(ct);
            var rows = await c.QueryAsync(sql, args);
            return rows.Select(r => (IDictionary<string, object?>)new Dictionary<string, object?>(
                (IDictionary<string, object?>)r, StringComparer.OrdinalIgnoreCase)).ToList();
        }
        catch (OracleException) { return []; }
    }

    private static string? N(string? s) => string.IsNullOrEmpty(s) ? null : s;
}

public sealed class DuplicateUserException : Exception;
