using System.Security.Cryptography;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Remaining workspace member routes and invitations (Go: WorkspaceService).</summary>
public sealed class MemberInviteService(WorkspaceService wsSvc, IMemberInviteStore store, IWorkspaceStore ws, IUserStore users, IInviteMailer mailer)
{
    private static bool ValidRole(short r) => r is Roles.Guest or Roles.Member or Roles.Admin or Roles.Owner;

    private static void RequireAdmin(short role)
    {
        if (role < Roles.Admin) throw new WorkspaceException(WsError.Forbidden);
    }

    private async Task<MemberRow> MemberInAsync(Workspace w, Guid pk, CancellationToken ct)
    {
        var m = await store.GetMemberByPkAsync(pk, ct);
        if (m is null || m.WorkspaceId != w.Id) throw new ExtrasException(ExError.MemberNotFound);
        return m;
    }

    public async Task<MemberRow> GetMemberAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        return await MemberInAsync(w, pk, ct);
    }

    public async Task<MemberRow> UpdateMemberRoleAsync(string slug, Guid pk, Guid userId, short role, CancellationToken ct)
    {
        if (!ValidRole(role)) throw new ExtrasException(ExError.InvalidRole);
        var (w, callerRole) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        RequireAdmin(callerRole);
        var m = await MemberInAsync(w, pk, ct);
        if (m.MemberId == w.OwnerId && userId != w.OwnerId) throw new WorkspaceException(WsError.Forbidden);
        if (role > callerRole || (role >= Roles.Owner && userId != w.OwnerId)) throw new WorkspaceException(WsError.Forbidden);
        m.UpdatedAt = await store.UpdateMemberRoleAsync(m.Id, role, ct);
        m.Role = role;
        return m;
    }

    public async Task DeleteMemberAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var (w, callerRole) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        RequireAdmin(callerRole);
        var m = await MemberInAsync(w, pk, ct);
        if (m.MemberId == w.OwnerId) throw new WorkspaceException(WsError.Forbidden);
        await store.SoftDeleteMemberAsync(w.Id, m.MemberId, ct);
    }

    /// <summary>Forbidden here means "owner cannot leave" (handler maps it to 400); non-members are Forbidden from the lookup too (as in Go).</summary>
    public async Task LeaveAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        if (w.OwnerId == userId) throw new WorkspaceException(WsError.Forbidden);
        await store.SoftDeleteMemberAsync(w.Id, userId, ct);
    }

    public async Task<WorkspaceInvite> CreateInviteAsync(string slug, Guid userId, string email, short role, CancellationToken ct)
    {
        if (!ValidRole(role)) throw new ExtrasException(ExError.InvalidRole);
        var (w, callerRole) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        RequireAdmin(callerRole);
        if (role > callerRole) throw new WorkspaceException(WsError.Forbidden);
        var inv = new WorkspaceInvite
        {
            Id = Guid.NewGuid(),
            WorkspaceId = w.Id,
            Email = email.Trim().ToLowerInvariant(),
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            Role = role,
            CreatedById = userId,
        };
        await store.CreateInviteAsync(inv, ct);
        try { await mailer.SendWorkspaceInviteAsync(inv, w, ct); } catch { /* best effort, like the queue publish in Go */ }
        return inv;
    }

    public async Task<IReadOnlyList<WorkspaceInvite>> ListInvitesAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        return await store.ListInvitesAsync(w.Id, ct);
    }

    private async Task<WorkspaceInvite> GetInviteCoreAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        var inv = await store.GetInviteByIdAsync(pk, ct);
        if (inv is null || inv.WorkspaceId != w.Id) throw new ExtrasException(ExError.InviteNotFound);
        return inv;
    }

    public Task<WorkspaceInvite> GetInviteAsync(string slug, Guid pk, Guid userId, CancellationToken ct) => GetInviteCoreAsync(slug, pk, userId, ct);

    public async Task DeleteInviteAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var inv = await GetInviteCoreAsync(slug, pk, userId, ct);
        var role = await ws.GetMemberRoleAsync(inv.WorkspaceId, userId, ct);
        if (role is null || role < Roles.Admin) throw new WorkspaceException(WsError.Forbidden);
        await store.SoftDeleteInviteAsync(pk, ct);
    }

    private async Task RequireEmailMatchAsync(string inviteEmail, Guid userId, CancellationToken ct)
    {
        var u = await users.GetByIdAsync(userId, ct);
        if (u?.Email is null || !string.Equals(u.Email, inviteEmail, StringComparison.OrdinalIgnoreCase))
            throw new ExtrasException(ExError.InviteNotFound);
    }

    public async Task<Workspace> JoinByTokenAsync(string token, Guid userId, CancellationToken ct)
    {
        var inv = await store.GetInviteByTokenAsync(token, ct) ?? throw new ExtrasException(ExError.InviteNotFound);
        var w = await store.GetWorkspaceByIdAsync(inv.WorkspaceId, ct) ?? throw new WorkspaceException(WsError.NotFound);
        await RequireEmailMatchAsync(inv.Email, userId, ct);
        await store.AcceptAsync(inv, w.Id, userId, ct);
        return w;
    }

    public async Task<Workspace> JoinByInviteIdAsync(string slug, Guid inviteId, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new WorkspaceException(WsError.NotFound);
        var inv = await store.GetInviteByIdAsync(inviteId, ct);
        if (inv is null || inv.WorkspaceId != w.Id || inv.Accepted) throw new ExtrasException(ExError.InviteNotFound);
        await RequireEmailMatchAsync(inv.Email, userId, ct);
        await store.AcceptAsync(inv, w.Id, userId, ct);
        return w;
    }

    /// <summary>Null when the user has no email (Go returns a nil slice, serialised as null).</summary>
    public async Task<IReadOnlyList<WorkspaceInvite>?> ListUserInvitationsAsync(Guid userId, CancellationToken ct)
    {
        var u = await users.GetByIdAsync(userId, ct);
        if (u?.Email is null) return null;
        return await store.ListPendingByEmailAsync(u.Email, ct);
    }
}
