using System.Data;
using Dapper;
using Devlane.Application.Projects;
using Devlane.Domain.Projects;

namespace Devlane.Infrastructure.Persistence.Projects;

/// <summary>Port of store.ProjectStore + store.ProjectInviteStore. Soft delete = set deleted_at (as GORM did).</summary>
public sealed class ProjectStore(IDbConnectionFactory db) : IProjectStore
{
    private const string Cols = @"id, workspace_id, name, description, identifier, slug, network, created_at, updated_at, created_by_id,
        default_assignee_id, project_lead_id, updated_by_id, default_state_id, emoji, icon_prop, module_view, cycle_view, issue_views_view,
        page_view, intake_view, is_time_tracking_enabled, guest_view_all_features, cover_image, timezone, archive_in, close_in, archived_at";

    private const string MemberCols = "id, project_id, workspace_id, member_id, role, created_at, updated_at";
    private const string InviteCols = @"id, project_id, workspace_id, email, accepted, token, message, responded_at, role, created_at,
        updated_at, created_by_id, updated_by_id";

    /// <summary>Chuyển Guid (có thể null) thành chuỗi.</summary>
    private static string S(Guid? g) => g?.ToString()!;
    /// <summary>Chuyển bool thành 1 hoặc 0.</summary>
    private static int B(bool b) => b ? 1 : 0;

    // ---- projects ----

    /// <inheritdoc />
    public async Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Project>(
            $"SELECT {Cols} FROM projects WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<Project?> GetByWorkspaceAndIdentifierAsync(Guid workspaceId, string identifier, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<Project>(
            $"SELECT {Cols} FROM projects WHERE workspace_id = :ws AND UPPER(identifier) = UPPER(:ident) AND deleted_at IS NULL",
            new { ws = workspaceId.ToString(), ident = identifier });
    }

    /// <inheritdoc />
    public async Task<bool> IsInWorkspaceAsync(Guid projectId, Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM projects WHERE id = :id AND workspace_id = :ws AND deleted_at IS NULL",
            new { id = projectId.ToString(), ws = workspaceId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Project>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Project>(
            $"SELECT {Cols} FROM projects WHERE workspace_id = :ws AND deleted_at IS NULL AND archived_at IS NULL ORDER BY created_at ASC",
            new { ws = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Project>> ListVisibleByWorkspaceAsync(Guid workspaceId, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Project>(
            $@"SELECT {Cols} FROM projects WHERE workspace_id = :ws AND deleted_at IS NULL AND archived_at IS NULL
               AND (network = {ProjectNetwork.Public} OR id IN (SELECT project_id FROM project_members WHERE member_id = :usr AND deleted_at IS NULL))
               ORDER BY created_at ASC", new { ws = workspaceId.ToString(), usr = userId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Project>> ListArchivedAsync(Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Project>(
            $"SELECT {Cols} FROM projects WHERE workspace_id = :ws AND deleted_at IS NULL AND archived_at IS NOT NULL ORDER BY archived_at DESC",
            new { ws = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Project>> ListArchivedVisibleAsync(Guid workspaceId, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Project>(
            $@"SELECT {Cols} FROM projects WHERE workspace_id = :ws AND deleted_at IS NULL AND archived_at IS NOT NULL
               AND (network = {ProjectNetwork.Public} OR id IN (SELECT project_id FROM project_members WHERE member_id = :usr AND deleted_at IS NULL))
               ORDER BY archived_at DESC", new { ws = workspaceId.ToString(), usr = userId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Project>> ListWithAutoArchiveAsync(CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Project>($"SELECT {Cols} FROM projects WHERE archive_in > 0 AND deleted_at IS NULL")).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Project>> ListWithAutoCloseAsync(CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Project>($"SELECT {Cols} FROM projects WHERE close_in > 0 AND deleted_at IS NULL")).AsList();
    }

    private const string InsertProject = @"INSERT INTO projects (id, workspace_id, name, identifier, network, created_at, updated_at, created_by_id,
        timezone) VALUES (:id, :ws, :name, :ident, :network, :now, :now, :createdBy, :tz)";

    /// <summary>Inserts the project and its creator's membership in one transaction.</summary>
    public async Task CreateWithCreatorMemberAsync(Project p, Guid creatorId, short role, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        p.CreatedAt = p.UpdatedAt = now;
        await c.ExecuteAsync(InsertProject, new
        {
            id = p.Id.ToString(),
            ws = p.WorkspaceId.ToString(),
            name = p.Name,
            ident = p.Identifier,
            network = (int)p.Network,
            now,
            createdBy = S(p.CreatedById),
            tz = p.Timezone,
        }, tx);
        await c.ExecuteAsync(
            @"INSERT INTO project_members (id, project_id, workspace_id, member_id, role, created_at, updated_at)
              VALUES (:id, :pid, :ws, :member, :role, :now, :now)",
            new { id = Guid.NewGuid().ToString(), pid = p.Id.ToString(), ws = p.WorkspaceId.ToString(), member = creatorId.ToString(), role = (int)role, now }, tx);
        tx.Commit();
    }

    /// <inheritdoc />
    public async Task UpdateAsync(Project p, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        p.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE projects SET name = :name, description = :description, identifier = :ident, slug = :slug, network = :network,
                updated_at = :now, created_by_id = :createdBy, default_assignee_id = :assignee, project_lead_id = :lead,
                updated_by_id = :updatedBy, default_state_id = :defState, emoji = :emoji, icon_prop = :iconProp,
                module_view = :moduleView, cycle_view = :cycleView, issue_views_view = :viewsView, page_view = :pageView,
                intake_view = :intakeView, is_time_tracking_enabled = :tracking, guest_view_all_features = :guest,
                cover_image = :cover, timezone = :tz, archive_in = :archiveIn, close_in = :closeIn, archived_at = :archivedAt
              WHERE id = :id",
            new
            {
                id = p.Id.ToString(),
                name = p.Name,
                description = new ClobParam(p.Description),
                ident = p.Identifier,
                slug = p.Slug,
                network = (int)p.Network,
                now = p.UpdatedAt,
                createdBy = S(p.CreatedById),
                assignee = S(p.DefaultAssigneeId),
                lead = S(p.ProjectLeadId),
                updatedBy = S(p.UpdatedById),
                defState = S(p.DefaultStateId),
                emoji = p.Emoji,
                iconProp = new ClobParam(string.IsNullOrWhiteSpace(p.IconProp) ? "{}" : p.IconProp),
                moduleView = B(p.ModuleView),
                cycleView = B(p.CycleView),
                viewsView = B(p.IssueViewsView),
                pageView = B(p.PageView),
                intakeView = B(p.IntakeView),
                tracking = B(p.IsTimeTrackingEnabled),
                guest = B(p.GuestViewAllFeatures),
                cover = new ClobParam(p.CoverImage),
                tz = p.Timezone,
                archiveIn = p.ArchiveIn,
                closeIn = p.CloseIn,
                archivedAt = p.ArchivedAt,
            });
    }

    /// <inheritdoc />
    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE projects SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE projects SET archived_at = :at WHERE id = :id AND deleted_at IS NULL",
            new { at = archived ? DateTime.UtcNow : (DateTime?)null, id = id.ToString() });
    }

    // ---- members ----

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProjectMember>> ListMembersAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ProjectMember>(
            $"SELECT {MemberCols} FROM project_members WHERE project_id = :pid AND deleted_at IS NULL", new { pid = projectId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<ProjectMember?> GetMemberAsync(Guid projectId, Guid memberId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ProjectMember>(
            $"SELECT {MemberCols} FROM project_members WHERE project_id = :pid AND member_id = :mid AND deleted_at IS NULL",
            new { pid = projectId.ToString(), mid = memberId.ToString() });
    }

    /// <inheritdoc />
    public async Task<ProjectMember?> GetMemberByPkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ProjectMember>(
            $"SELECT {MemberCols} FROM project_members WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task UpdateMemberRoleAsync(ProjectMember m, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        m.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE project_members SET role = :role, updated_at = :now WHERE id = :id",
            new { role = (int)m.Role, now = m.UpdatedAt, id = m.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task DeleteMemberAsync(Guid projectId, Guid memberId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE project_members SET deleted_at = :now WHERE project_id = :pid AND member_id = :mid AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, pid = projectId.ToString(), mid = memberId.ToString() });
    }

    /// <inheritdoc />
    public async Task DeleteMemberByPkAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE project_members SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <summary>Adds (or revives a soft-deleted row for) the member; project_members has UNIQUE(project_id, member_id).</summary>
    private static async Task UpsertMemberAsync(IDbConnection c, IDbTransaction tx, Guid projectId, Guid workspaceId, Guid userId, short role)
    {
        var now = DateTime.UtcNow;
        var existing = await c.ExecuteScalarAsync<string?>(
            "SELECT id FROM project_members WHERE project_id = :pid AND member_id = :mid",
            new { pid = projectId.ToString(), mid = userId.ToString() }, tx);
        if (existing is not null)
        {
            await c.ExecuteAsync("UPDATE project_members SET deleted_at = NULL, role = :role, updated_at = :now WHERE id = :id",
                new { role = (int)role, now, id = existing }, tx);
        }
        else
        {
            await c.ExecuteAsync(
                @"INSERT INTO project_members (id, project_id, workspace_id, member_id, role, created_at, updated_at)
                  VALUES (:id, :pid, :ws, :mid, :role, :now, :now)",
                new { id = Guid.NewGuid().ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), mid = userId.ToString(), role = (int)role, now }, tx);
        }
    }

    /// <summary>Marks the invite accepted and adds the user to the project in one transaction.</summary>
    public async Task AcceptInviteAsync(ProjectInvite inv, Project p, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync("UPDATE project_member_invites SET accepted = 1, updated_at = :now WHERE id = :id",
            new { now, id = inv.Id.ToString() }, tx);
        await UpsertMemberAsync(c, tx, p.Id, p.WorkspaceId, userId, inv.Role);
        tx.Commit();
        inv.Accepted = true;
    }

    // ---- invites ----

    /// <inheritdoc />
    public async Task CreateInviteAsync(ProjectInvite inv, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        inv.CreatedAt = inv.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO project_member_invites (id, project_id, workspace_id, email, accepted, token, role, created_at, updated_at, created_by_id)
              VALUES (:id, :pid, :ws, :email, 0, :token, :role, :now, :now, :createdBy)",
            new
            {
                id = inv.Id.ToString(),
                pid = inv.ProjectId.ToString(),
                ws = inv.WorkspaceId.ToString(),
                email = inv.Email,
                token = inv.Token,
                role = (int)inv.Role,
                now = inv.CreatedAt,
                createdBy = S(inv.CreatedById),
            });
    }

    /// <inheritdoc />
    public async Task<ProjectInvite?> GetInviteByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<ProjectInvite>(
            $"SELECT {InviteCols} FROM project_member_invites WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<ProjectInvite?> GetInviteByTokenAsync(string token, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ProjectInvite>(
            $"SELECT {InviteCols} FROM project_member_invites WHERE token = :token AND deleted_at IS NULL AND accepted = 0", new { token });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProjectInvite>> ListInvitesAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ProjectInvite>(
            $"SELECT {InviteCols} FROM project_member_invites WHERE project_id = :pid AND deleted_at IS NULL", new { pid = projectId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProjectInvite>> ListPendingInvitesByEmailAsync(string email, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ProjectInvite>(
            $"SELECT {InviteCols} FROM project_member_invites WHERE email = :email AND accepted = 0 AND deleted_at IS NULL", new { email })).AsList();
    }

    /// <inheritdoc />
    public async Task DeleteInviteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE project_member_invites SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, id = id.ToString() });
    }
}
