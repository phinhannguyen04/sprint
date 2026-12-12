using Dapper;
using Devlane.Application.Instance;
using Devlane.Domain.Instance;
using Devlane.Domain.Workspaces;

namespace Devlane.Infrastructure.Persistence.Instance;

/// <summary>Truy cập dữ liệu quản trị viên instance (xoá mềm qua deleted_at).</summary>
public sealed class InstanceAdminStore(IDbConnectionFactory db) : IInstanceAdminStore
{
    /// <inheritdoc />
    public async Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM instance_admins WHERE user_id = :usr AND role >= :rl AND deleted_at IS NULL",
            new { usr = userId.ToString(), rl = (int)Roles.Admin }) > 0;
    }

    /// <inheritdoc />
    public async Task<InstanceAdminRow?> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<InstanceAdminRow>(
            @"SELECT id, user_id, role, is_verified, created_at, updated_at FROM instance_admins
              WHERE user_id = :usr AND deleted_at IS NULL", new { usr = userId.ToString() });
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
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
        if (ids.Count <= 1)
        {
            tx.Rollback();
            throw new LastAdminException();
        }
        await c.ExecuteAsync("UPDATE instance_admins SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, id = id.ToString() }, tx);
        tx.Commit();
    }
}
