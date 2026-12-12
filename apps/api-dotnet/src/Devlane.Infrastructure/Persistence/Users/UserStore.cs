using Dapper;
using Devlane.Application.Users;
using Devlane.Domain.Users;

namespace Devlane.Infrastructure.Persistence.Users;

/// <summary>Pure data access (Go: store.UserStore). Soft-deleted rows are excluded.</summary>
public sealed class UserStore(IDbConnectionFactory db) : IUserStore
{
    private const string Cols = @"id, password, username, email, first_name, last_name, display_name, avatar,
        cover_image, is_active, is_onboarded, is_password_autoset, user_timezone, date_joined, created_at, updated_at";

    /// <inheritdoc />
    public async Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<User>(
            $"SELECT {Cols} FROM users WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<User>(
            $"SELECT {Cols} FROM users WHERE email = :email AND deleted_at IS NULL", new { email });
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM users WHERE deleted_at IS NULL");
    }
}
