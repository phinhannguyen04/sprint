using System.Security.Cryptography;
using Devlane.Application.Common;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Thành viên workspace và lời mời.</summary>
public sealed class MemberInviteService(WorkspaceService wsSvc, IMemberInviteStore store, IWorkspaceStore ws, IUserStore users, IInviteMailer mailer)
{
    /// <summary>Kiểm tra giá trị vai trò có hợp lệ hay không.</summary>
    private static bool ValidRole(short r) => r is Roles.Guest or Roles.Member or Roles.Admin or Roles.Owner;

    /// <summary>Bảo đảm vai trò là quản trị trở lên.</summary>
    private static void RequireAdmin(short role)
    {
        if (role < Roles.Admin)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
    }

    /// <summary>Lấy thành viên thuộc workspace; ném lỗi nếu không tìm thấy.</summary>
    private async Task<MemberRow> MemberInAsync(Workspace w, Guid pk, CancellationToken ct)
    {
        var m = await store.GetMemberByPkAsync(pk, ct);
        if (m is null || m.WorkspaceId != w.Id)
        {
            throw new ServiceException<ExError>(ExError.MemberNotFound);
        }
        return m;
    }

    /// <summary>Lấy một thành viên của workspace.</summary>
    public async Task<MemberRow> GetMemberAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        return await MemberInAsync(w, pk, ct);
    }

    /// <summary>Đổi vai trò thành viên, kiểm soát theo vai trò của người gọi.</summary>
    public async Task<MemberRow> UpdateMemberRoleAsync(string slug, Guid pk, Guid userId, short role, CancellationToken ct)
    {
        if (!ValidRole(role))
        {
            throw new ServiceException<ExError>(ExError.InvalidRole);
        }
        var (w, callerRole) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        RequireAdmin(callerRole);
        var m = await MemberInAsync(w, pk, ct);
        if (m.MemberId == w.OwnerId && userId != w.OwnerId)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        if (role > callerRole || (role >= Roles.Owner && userId != w.OwnerId))
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        m.UpdatedAt = await store.UpdateMemberRoleAsync(m.Id, role, ct);
        m.Role = role;
        return m;
    }

    /// <summary>Gỡ thành viên khỏi workspace, không cho gỡ chủ sở hữu.</summary>
    public async Task DeleteMemberAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var (w, callerRole) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        RequireAdmin(callerRole);
        var m = await MemberInAsync(w, pk, ct);
        if (m.MemberId == w.OwnerId)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        await store.SoftDeleteMemberAsync(w.Id, m.MemberId, ct);
    }

    /// <summary>Forbidden ở đây nghĩa là chủ sở hữu không được rời (trả 400); người không phải thành viên cũng nhận Forbidden từ bước tra cứu.</summary>
    public async Task LeaveAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        if (w.OwnerId == userId)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        await store.SoftDeleteMemberAsync(w.Id, userId, ct);
    }

    /// <summary>Tạo lời mời vào workspace và gửi email.</summary>
    public async Task<WorkspaceInvite> CreateInviteAsync(string slug, Guid userId, string email, short role, CancellationToken ct)
    {
        if (!ValidRole(role))
        {
            throw new ServiceException<ExError>(ExError.InvalidRole);
        }
        var (w, callerRole) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        RequireAdmin(callerRole);
        if (role > callerRole)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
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
        try
        {
            await mailer.SendWorkspaceInviteAsync(inv, w, ct);
        }
        catch { /* best effort, like the queue publish in Go */ }
        return inv;
    }

    /// <summary>Liệt kê lời mời của workspace.</summary>
    public async Task<IReadOnlyList<WorkspaceInvite>> ListInvitesAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        return await store.ListInvitesAsync(w.Id, ct);
    }

    /// <summary>Lấy lời mời thuộc workspace; ném lỗi nếu không tìm thấy.</summary>
    private async Task<WorkspaceInvite> GetInviteCoreAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var (w, _) = await wsSvc.GetWithRoleAsync(slug, userId, ct);
        var inv = await store.GetInviteByIdAsync(pk, ct);
        if (inv is null || inv.WorkspaceId != w.Id)
        {
            throw new ServiceException<ExError>(ExError.InviteNotFound);
        }
        return inv;
    }

    /// <summary>Lấy một lời mời của workspace.</summary>
    public Task<WorkspaceInvite> GetInviteAsync(string slug, Guid pk, Guid userId, CancellationToken ct) => GetInviteCoreAsync(slug, pk, userId, ct);

    /// <summary>Thu hồi lời mời (chỉ quản trị).</summary>
    public async Task DeleteInviteAsync(string slug, Guid pk, Guid userId, CancellationToken ct)
    {
        var inv = await GetInviteCoreAsync(slug, pk, userId, ct);
        var role = await ws.GetMemberRoleAsync(inv.WorkspaceId, userId, ct);
        if (role is null || role < Roles.Admin)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        await store.SoftDeleteInviteAsync(pk, ct);
    }

    /// <summary>Bảo đảm email được mời khớp với email của người dùng.</summary>
    private async Task RequireEmailMatchAsync(string inviteEmail, Guid userId, CancellationToken ct)
    {
        var u = await users.GetByIdAsync(userId, ct);
        if (u?.Email is null || !string.Equals(u.Email, inviteEmail, StringComparison.OrdinalIgnoreCase))
        {
            throw new ServiceException<ExError>(ExError.InviteNotFound);
        }
    }

    /// <summary>Tham gia workspace bằng token lời mời.</summary>
    public async Task<Workspace> JoinByTokenAsync(string token, Guid userId, CancellationToken ct)
    {
        var inv = await store.GetInviteByTokenAsync(token, ct) ?? throw new ServiceException<ExError>(ExError.InviteNotFound);
        var w = await store.GetWorkspaceByIdAsync(inv.WorkspaceId, ct) ?? throw new ServiceException<WsError>(WsError.NotFound);
        await RequireEmailMatchAsync(inv.Email, userId, ct);
        await store.AcceptAsync(inv, w.Id, userId, ct);
        return w;
    }

    /// <summary>Tham gia workspace bằng id lời mời.</summary>
    public async Task<Workspace> JoinByInviteIdAsync(string slug, Guid inviteId, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new ServiceException<WsError>(WsError.NotFound);
        var inv = await store.GetInviteByIdAsync(inviteId, ct);
        if (inv is null || inv.WorkspaceId != w.Id || inv.Accepted)
        {
            throw new ServiceException<ExError>(ExError.InviteNotFound);
        }
        await RequireEmailMatchAsync(inv.Email, userId, ct);
        await store.AcceptAsync(inv, w.Id, userId, ct);
        return w;
    }

    /// <summary>Null khi người dùng không có email (client nhận null).</summary>
    public async Task<IReadOnlyList<WorkspaceInvite>?> ListUserInvitationsAsync(Guid userId, CancellationToken ct)
    {
        var u = await users.GetByIdAsync(userId, ct);
        if (u?.Email is null)
        {
            return null;
        }
        return await store.ListPendingByEmailAsync(u.Email, ct);
    }
}
