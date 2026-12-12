using Dapper;
using Devlane.Application.Workspaces;
using Devlane.Domain.Workspaces;

namespace Devlane.Infrastructure.Persistence.Workspaces;

/// <summary>Port of store.WorkspaceStore. Soft delete = set deleted_at (as GORM did).</summary>
public sealed class WorkspaceStore(IDbConnectionFactory db) : IWorkspaceStore
{
    private const string WsCols = @"id, name, logo, slug, created_at, updated_at, created_by_id, owner_id,
        updated_by_id, organization_size, timezone, background_color";

    /// <inheritdoc />
    public async Task<Workspace?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Workspace>(
            $"SELECT {WsCols} FROM workspaces WHERE slug = :slug AND deleted_at IS NULL", new { slug });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Workspace>> ListByMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<Workspace>(
            @"SELECT w.id, w.name, w.logo, w.slug, w.created_at, w.updated_at, w.created_by_id, w.owner_id,
                     w.updated_by_id, w.organization_size, w.timezone, w.background_color
              FROM workspaces w
              JOIN workspace_members m ON m.workspace_id = w.id AND m.deleted_at IS NULL
              WHERE m.member_id = :memberId AND w.deleted_at IS NULL", new { memberId = memberId.ToString() });
        return rows.AsList();
    }

    /// <inheritdoc />
    public async Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM workspaces WHERE slug = :slug AND deleted_at IS NULL AND (:ex IS NULL OR id <> :ex)",
            new { slug, ex = excludeId?.ToString() }) > 0;
    }

    /// <summary>Creates the workspace and its owner membership atomically (Go did two best-effort inserts).</summary>
    public async Task CreateWithOwnerAsync(Workspace w, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync(
            @"INSERT INTO workspaces (id, name, slug, owner_id, created_by_id, organization_size)
              VALUES (:id, :name, :slug, :owner, :owner, :orgSize)",
            new { id = w.Id.ToString(), name = w.Name, slug = w.Slug, owner = w.OwnerId.ToString(), orgSize = w.OrganizationSize }, tx);
        await c.ExecuteAsync(
            "INSERT INTO workspace_members (id, workspace_id, member_id, role) VALUES (:id, :ws, :member, :role)",
            new { id = Guid.NewGuid().ToString(), ws = w.Id.ToString(), member = w.OwnerId.ToString(), role = (int)Roles.Owner }, tx);
        tx.Commit();
        var fresh = await c.QuerySingleAsync<Workspace>($"SELECT {WsCols} FROM workspaces WHERE id = :id", new { id = w.Id.ToString() });
        w.CreatedAt = fresh.CreatedAt;
        w.UpdatedAt = fresh.UpdatedAt;
        w.Timezone = fresh.Timezone;
    }

    /// <inheritdoc />
    public async Task UpdateAsync(Workspace w, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        w.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            "UPDATE workspaces SET name = :name, slug = :slug, logo = :logo, updated_at = :updatedAt WHERE id = :id",
            new { name = w.Name, slug = w.Slug, logo = w.Logo, updatedAt = w.UpdatedAt, id = w.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE workspaces SET deleted_at = :now WHERE id = :id", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<short?> GetMemberRoleAsync(Guid workspaceId, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<short?>(
            "SELECT role FROM workspace_members WHERE workspace_id = :workspaceId AND member_id = :userId AND deleted_at IS NULL",
            new { workspaceId = workspaceId.ToString(), userId = userId.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkspaceMember>> ListMembersAsync(Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<WorkspaceMember>(
            @"SELECT m.id, m.workspace_id, m.member_id, m.role, m.created_at, m.updated_at,
                     u.display_name AS member_display_name, u.email AS member_email, u.avatar AS member_avatar
              FROM workspace_members m
              JOIN users u ON u.id = m.member_id AND u.deleted_at IS NULL
              WHERE m.workspace_id = :workspaceId AND m.deleted_at IS NULL", new { workspaceId = workspaceId.ToString() });
        return rows.AsList();
    }

    /// <inheritdoc />
    public async Task<string?> GetSlugByIdAsync(Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<string>("SELECT slug FROM workspaces WHERE id = :p_id", new { p_id = workspaceId.ToString() });
    }
}
