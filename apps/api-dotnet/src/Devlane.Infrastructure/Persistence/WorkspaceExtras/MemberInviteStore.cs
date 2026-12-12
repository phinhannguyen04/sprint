using Dapper;
using Devlane.Application.WorkspaceExtras;
using Devlane.Domain.Workspaces;

namespace Devlane.Infrastructure.Persistence.WorkspaceExtras;

/// <summary>Member-by-pk operations and workspace_member_invites (Go: WorkspaceStore member methods + WorkspaceInviteStore).</summary>
public sealed class MemberInviteStore(IDbConnectionFactory db) : IMemberInviteStore
{
    private const string MemberCols = "id, workspace_id, member_id, role, created_at, updated_at";
    private const string InviteCols = @"id, workspace_id, email, accepted, token, message, responded_at, role, created_at, updated_at,
        created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task<Workspace?> GetWorkspaceByIdAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Workspace>(
            @"SELECT id, name, logo, slug, created_at, updated_at, created_by_id, owner_id, updated_by_id, organization_size,
                     timezone, background_color FROM workspaces WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<MemberRow?> GetMemberByPkAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<MemberRow>(
            $"SELECT {MemberCols} FROM workspace_members WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<DateTime> UpdateMemberRoleAsync(Guid id, short role, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE workspace_members SET role = :role, updated_at = :now WHERE id = :id",
            new { role = (int)role, now, id = id.ToString() });
        return now;
    }

    /// <inheritdoc />
    public async Task SoftDeleteMemberAsync(Guid workspaceId, Guid memberId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            "UPDATE workspace_members SET deleted_at = :now WHERE workspace_id = :w AND member_id = :m AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, w = workspaceId.ToString(), m = memberId.ToString() });
    }

    /// <inheritdoc />
    public async Task CreateInviteAsync(WorkspaceInvite inv, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO workspace_member_invites (id, workspace_id, email, accepted, token, role, created_by_id)
              VALUES (:id, :w, :email, 0, :token, :role, :cb)",
            new { id = inv.Id.ToString(), w = inv.WorkspaceId.ToString(), email = inv.Email, token = inv.Token, role = (int)inv.Role, cb = inv.CreatedById?.ToString() });
        var fresh = await c.QuerySingleAsync<WorkspaceInvite>($"SELECT {InviteCols} FROM workspace_member_invites WHERE id = :id", new { id = inv.Id.ToString() });
        inv.CreatedAt = fresh.CreatedAt;
        inv.UpdatedAt = fresh.UpdatedAt;
    }

    /// <inheritdoc />
    public async Task<WorkspaceInvite?> GetInviteByIdAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<WorkspaceInvite>(
            $"SELECT {InviteCols} FROM workspace_member_invites WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<WorkspaceInvite?> GetInviteByTokenAsync(string token, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceInvite>(
            $"SELECT {InviteCols} FROM workspace_member_invites WHERE token = :t AND deleted_at IS NULL AND accepted = 0", new { t = token });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkspaceInvite>> ListInvitesAsync(Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<WorkspaceInvite>(
            $"SELECT {InviteCols} FROM workspace_member_invites WHERE workspace_id = :w AND deleted_at IS NULL ORDER BY created_at",
            new { w = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkspaceInvite>> ListPendingByEmailAsync(string email, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<WorkspaceInvite>(
            $"SELECT {InviteCols} FROM workspace_member_invites WHERE email = :e AND accepted = 0 AND deleted_at IS NULL ORDER BY created_at",
            new { e = email })).AsList();
    }

    /// <inheritdoc />
    public async Task SoftDeleteInviteAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE workspace_member_invites SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <summary>Marks the invite accepted and adds/revives the membership atomically (Go: upsertWorkspaceMember).</summary>
    public async Task AcceptAsync(WorkspaceInvite inv, Guid workspaceId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE workspace_member_invites SET accepted = 1, updated_at = :now WHERE id = :id",
            new { now, id = inv.Id.ToString() }, tx);
        var existing = await c.ExecuteScalarAsync<string?>(
            "SELECT id FROM workspace_members WHERE workspace_id = :w AND member_id = :m", new { w = workspaceId.ToString(), m = userId.ToString() }, tx);
        if (existing is not null)
        {
            await c.ExecuteAsync("UPDATE workspace_members SET deleted_at = NULL, role = :role, updated_at = :now WHERE id = :id",
                new { role = (int)inv.Role, now, id = existing }, tx);
        }
        else
        {
            await c.ExecuteAsync("INSERT INTO workspace_members (id, workspace_id, member_id, role) VALUES (:id, :w, :m, :role)",
                new { id = Guid.NewGuid().ToString(), w = workspaceId.ToString(), m = userId.ToString(), role = (int)inv.Role }, tx);
        }
        tx.Commit();
        inv.Accepted = true;
    }
}
