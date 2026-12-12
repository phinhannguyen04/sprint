using System.Security.Cryptography;
using Devlane.Application.Common;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Projects;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Projects;

/// <summary>
/// Nghiệp vụ project. Tính năng khác kiểm tra quyền qua <see cref="GetWithRoleAsync"/> (vai trò ở workspace và project,
/// áp dụng chế độ hiển thị) và <see cref="GetByIdAsync"/>.
/// </summary>
public sealed class ProjectService(IProjectStore ps, WorkspaceService wss, IUserStore users)
{
    /// <summary>Kiểm tra giá trị vai trò có hợp lệ hay không.</summary>
    private static bool ValidRole(short r) => r is Roles.Guest or Roles.Member or Roles.Admin or Roles.Owner;

    /// <summary>Lấy project theo id, không kiểm tra quyền.</summary>
    public Task<Project?> GetByIdAsync(Guid projectId, CancellationToken ct = default) => ps.GetByIdAsync(projectId, ct);

    /// <summary>
    /// Tìm workspace và project cho người gọi: phải là thành viên workspace, project phải thuộc workspace, project bí mật phải được phép xem.
    /// Không đạt thì ném ServiceException với ProjectError.NotFound hoặc Forbidden (đều trả 404).
    /// <paramref name="wsMissingIsForbidden"/> dành cho state và label, nơi workspace không tồn tại được coi là Forbidden.
    /// </summary>
    public async Task<ProjectAccess> GetWithRoleAsync(string workspaceSlug, Guid projectId, Guid userId, CancellationToken ct = default,
        bool wsMissingIsForbidden = false)
    {
        var (w, wrole) = await WorkspaceAsync(workspaceSlug, userId, ct, wsMissingIsForbidden);
        var p = await ps.GetByIdAsync(projectId, ct);
        if (p is null || p.WorkspaceId != w.Id)
        {
            throw new ServiceException<ProjectError>(ProjectError.NotFound);
        }
        var pm = await ps.GetMemberAsync(projectId, userId, ct);
        if (p.Network != ProjectNetwork.Public && wrole < Roles.Admin && pm is null)
        {
            throw new ServiceException<ProjectError>(ProjectError.NotFound);
        }
        return new ProjectAccess(p, w, wrole, pm?.Role);
    }

    /// <summary>Lấy workspace và vai trò của người dùng, chuyển lỗi sang lỗi project.</summary>
    private async Task<(Workspace W, short Role)> WorkspaceAsync(string slug, Guid userId, CancellationToken ct, bool wsMissingIsForbidden = false)
    {
        try
        {
            return await wss.GetWithRoleAsync(slug, userId, ct);
        }
        catch (ServiceException<WsError> e) when (e.Code == WsError.NotFound)
        {
            throw new ServiceException<ProjectError>(wsMissingIsForbidden ? ProjectError.Forbidden : ProjectError.NotFound);
        }
        catch (ServiceException<WsError>)
        {
            throw new ServiceException<ProjectError>(ProjectError.Forbidden);
        }
    }

    /// <summary>Lấy project mà người dùng có quyền truy cập.</summary>
    public async Task<Project> GetAsync(string slug, Guid projectId, Guid userId, CancellationToken ct) =>
        (await GetWithRoleAsync(slug, projectId, userId, ct)).Project;

    /// <summary>Liệt kê project người dùng được thấy; quản trị thấy tất cả.</summary>
    public async Task<IReadOnlyList<Project>> ListByWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await WorkspaceAsync(slug, userId, ct);
        return role >= Roles.Admin ? await ps.ListByWorkspaceAsync(w.Id, ct) : await ps.ListVisibleByWorkspaceAsync(w.Id, userId, ct);
    }

    /// <summary>Liệt kê project đã lưu trữ mà người dùng được thấy.</summary>
    public async Task<IReadOnlyList<Project>> ListArchivedAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await WorkspaceAsync(slug, userId, ct);
        return role >= Roles.Admin ? await ps.ListArchivedAsync(w.Id, ct) : await ps.ListArchivedVisibleAsync(w.Id, userId, ct);
    }

    /// <summary>Tạo project mới trong workspace.</summary>
    public async Task<Project> CreateAsync(string slug, string name, string identifier, Guid userId, CancellationToken ct)
    {
        var (w, _) = await WorkspaceAsync(slug, userId, ct);
        if (identifier != "" && identifier.EnumerateRunes().Count() > 7)
        {
            throw new ServiceException<ProjectError>(ProjectError.IdentifierTooLong);
        }
        var p = new Project { Id = Guid.NewGuid(), WorkspaceId = w.Id, Name = name, Identifier = identifier == "" ? null : identifier, CreatedById = userId, Timezone = "UTC" };
        await ps.CreateWithCreatorMemberAsync(p, userId, Roles.Admin, ct);
        return p;
    }

    /// <summary>Cập nhật project (yêu cầu quyền quản trị).</summary>
    public async Task<Project> UpdateAsync(string slug, Guid projectId, Guid userId, ProjectPatch b, CancellationToken ct)
    {
        var a = await GetWithRoleAsync(slug, projectId, userId, ct);
        a.CallerAdminRole();
        var p = a.Project;
        if (b.Name is not null)
        {
            p.Name = b.Name;
        }
        if (b.Identifier is not null)
        {
            if (b.Identifier != "" && b.Identifier.EnumerateRunes().Count() > 7)
            {
                throw new ServiceException<ProjectError>(ProjectError.IdentifierTooLong);
            }
            p.Identifier = b.Identifier;
        }
        if (b.Description is not null)
        {
            p.Description = b.Description;
        }
        if (b.Timezone is not null)
        {
            p.Timezone = b.Timezone;
        }
        if (b.CoverImage is not null)
        {
            p.CoverImage = b.CoverImage;
        }
        if (b.Emoji is not null)
        {
            p.Emoji = b.Emoji;
        }
        if (b.IconProp is not null)
        {
            p.IconProp = b.IconProp.ToJsonString();
            if (b.IconProp.Count > 0)
            {
                p.Emoji = "";
            }
        }
        if (b.LeadSet)
        {
            p.ProjectLeadId = b.Lead;
        }
        if (b.AssigneeSet)
        {
            p.DefaultAssigneeId = b.Assignee;
        }
        if (b.GuestViewAllFeatures is { } g)
        {
            p.GuestViewAllFeatures = g;
        }
        if (b.Network is { } n)
        {
            if (n != ProjectNetwork.Public && n != ProjectNetwork.Secret)
            {
                throw new ServiceException<ProjectError>(ProjectError.InvalidNetwork);
            }
            p.Network = n;
        }
        if (b.ModuleView is { } mv)
        {
            p.ModuleView = mv;
        }
        if (b.CycleView is { } cv)
        {
            p.CycleView = cv;
        }
        if (b.IssueViewsView is { } iv)
        {
            p.IssueViewsView = iv;
        }
        if (b.PageView is { } pv)
        {
            p.PageView = pv;
        }
        if (b.IntakeView is { } inv)
        {
            p.IntakeView = inv;
        }
        if (b.IsTimeTrackingEnabled is { } tt)
        {
            p.IsTimeTrackingEnabled = tt;
        }
        if (b.ArchiveIn is { } ai)
        {
            if (ai < 0)
            {
                throw new ServiceException<ProjectError>(ProjectError.InvalidArchiveIn);
            }
            p.ArchiveIn = ai;
        }
        if (b.CloseIn is { } ci)
        {
            if (ci < 0)
            {
                throw new ServiceException<ProjectError>(ProjectError.InvalidCloseIn);
            }
            p.CloseIn = ci;
        }
        await ps.UpdateAsync(p, ct);
        return p;
    }

    /// <summary>Xoá project (yêu cầu quyền quản trị).</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await GetWithRoleAsync(slug, projectId, userId, ct);
        a.CallerAdminRole();
        await ps.SoftDeleteAsync(projectId, ct);
    }

    /// <summary>Lưu trữ hoặc bỏ lưu trữ project (yêu cầu quyền quản trị).</summary>
    public async Task SetArchivedAsync(string slug, Guid projectId, Guid userId, bool archived, CancellationToken ct)
    {
        var a = await GetWithRoleAsync(slug, projectId, userId, ct);
        a.CallerAdminRole();
        await ps.SetArchivedAsync(projectId, archived, ct);
    }

    // ---- members ----

    /// <summary>Liệt kê thành viên của project.</summary>
    public async Task<IReadOnlyList<ProjectMember>> ListMembersAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await GetWithRoleAsync(slug, projectId, userId, ct);
        return await ps.ListMembersAsync(projectId, ct);
    }

    /// <summary>Lấy một thành viên thuộc project; ném lỗi nếu không tìm thấy.</summary>
    public async Task<ProjectMember> GetMemberAsync(string slug, Guid projectId, Guid pk, Guid userId, CancellationToken ct)
    {
        await GetWithRoleAsync(slug, projectId, userId, ct);
        var m = await ps.GetMemberByPkAsync(pk, ct);
        if (m is null || m.ProjectId != projectId)
        {
            throw new ServiceException<ProjectError>(ProjectError.MemberNotFound);
        }
        return m;
    }

    /// <summary>Đổi vai trò thành viên, kiểm soát theo vai trò của người gọi.</summary>
    public async Task<ProjectMember> UpdateMemberRoleAsync(string slug, Guid projectId, Guid pk, Guid userId, short role, CancellationToken ct)
    {
        if (!ValidRole(role))
        {
            throw new ServiceException<ProjectError>(ProjectError.InvalidRole);
        }
        var a = await GetWithRoleAsync(slug, projectId, userId, ct);
        var callerRole = a.CallerAdminRole();
        var owner = a.Workspace.OwnerId;
        var m = await ps.GetMemberByPkAsync(pk, ct);
        if (m is null || m.ProjectId != projectId)
        {
            throw new ServiceException<ProjectError>(ProjectError.MemberNotFound);
        }
        if (m.MemberId == owner && userId != owner)
        {
            throw new ServiceException<ProjectError>(ProjectError.Forbidden);
        }
        if (userId != owner && m.Role > callerRole)
        {
            throw new ServiceException<ProjectError>(ProjectError.Forbidden);
        }
        if (role > callerRole || (role >= Roles.Owner && userId != owner))
        {
            throw new ServiceException<ProjectError>(ProjectError.Forbidden);
        }
        m.Role = role;
        await ps.UpdateMemberRoleAsync(m, ct);
        return m;
    }

    /// <summary>Gỡ một thành viên khỏi project, kiểm soát theo vai trò của người gọi.</summary>
    public async Task DeleteMemberAsync(string slug, Guid projectId, Guid pk, Guid userId, CancellationToken ct)
    {
        var a = await GetWithRoleAsync(slug, projectId, userId, ct);
        var callerRole = a.CallerAdminRole();
        var owner = a.Workspace.OwnerId;
        var m = await ps.GetMemberByPkAsync(pk, ct);
        if (m is null || m.ProjectId != projectId)
        {
            throw new ServiceException<ProjectError>(ProjectError.MemberNotFound);
        }
        if (m.MemberId == owner)
        {
            throw new ServiceException<ProjectError>(ProjectError.Forbidden);
        }
        if (userId != owner && m.Role > callerRole)
        {
            throw new ServiceException<ProjectError>(ProjectError.Forbidden);
        }
        if (m.MemberId is { } mid)
        {
            await ps.DeleteMemberAsync(projectId, mid, ct);
        }
        else
        {
            await ps.DeleteMemberByPkAsync(m.Id, ct);
        }
    }

    /// <summary>Người dùng tự rời project.</summary>
    public async Task LeaveAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await GetWithRoleAsync(slug, projectId, userId, ct);
        await ps.DeleteMemberAsync(projectId, userId, ct);
    }

    // ---- invites ----

    /// <summary>Tạo lời mời vào project.</summary>
    public async Task<ProjectInvite> CreateInviteAsync(string slug, Guid projectId, Guid userId, string email, short role, CancellationToken ct)
    {
        if (!ValidRole(role))
        {
            throw new ServiceException<ProjectError>(ProjectError.InvalidRole);
        }
        var a = await GetWithRoleAsync(slug, projectId, userId, ct);
        var callerRole = a.CallerAdminRole();
        if (role > callerRole || (role >= Roles.Owner && userId != a.Workspace.OwnerId))
        {
            throw new ServiceException<ProjectError>(ProjectError.Forbidden);
        }
        var inv = new ProjectInvite
        {
            Id = Guid.NewGuid(),
            ProjectId = a.Project.Id,
            WorkspaceId = a.Project.WorkspaceId,
            Email = email.Trim().ToLowerInvariant(),
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            Role = role,
            CreatedById = userId,
        };
        await ps.CreateInviteAsync(inv, ct);
        return inv;
    }

    /// <summary>Liệt kê lời mời của project.</summary>
    public async Task<IReadOnlyList<ProjectInvite>> ListInvitesAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await GetWithRoleAsync(slug, projectId, userId, ct);
        return await ps.ListInvitesAsync(projectId, ct);
    }

    /// <summary>Lấy một lời mời thuộc project.</summary>
    public async Task<ProjectInvite> GetInviteAsync(string slug, Guid projectId, Guid inviteId, Guid userId, CancellationToken ct)
    {
        await GetWithRoleAsync(slug, projectId, userId, ct);
        var inv = await ps.GetInviteByIdAsync(inviteId, ct);
        if (inv is null || inv.ProjectId != projectId)
        {
            throw new ServiceException<ProjectError>(ProjectError.InviteNotFound);
        }
        return inv;
    }

    /// <summary>Thu hồi một lời mời.</summary>
    public async Task DeleteInviteAsync(string slug, Guid projectId, Guid inviteId, Guid userId, CancellationToken ct)
    {
        var a = await GetWithRoleAsync(slug, projectId, userId, ct);
        var inv = await ps.GetInviteByIdAsync(inviteId, ct);
        if (inv is null || inv.ProjectId != projectId)
        {
            throw new ServiceException<ProjectError>(ProjectError.InviteNotFound);
        }
        a.CallerAdminRole();
        await ps.DeleteInviteAsync(inviteId, ct);
    }

    // The invite's email must match the authenticated user's, so a leaked token can't be redeemed by another account.
    /// <summary>Bảo đảm email được mời khớp với email của người dùng.</summary>
    private async Task RequireInviteEmailMatchAsync(string inviteEmail, Guid userId, CancellationToken ct)
    {
        var u = await users.GetByIdAsync(userId, ct);
        if (u?.Email is null || !string.Equals(u.Email, inviteEmail, StringComparison.OrdinalIgnoreCase))
        {
            throw new ServiceException<ProjectError>(ProjectError.InviteNotFound);
        }
    }

    /// <summary>Tham gia project bằng token lời mời.</summary>
    public async Task<Project> JoinByTokenAsync(string token, Guid userId, CancellationToken ct)
    {
        var inv = await ps.GetInviteByTokenAsync(token, ct) ?? throw new ServiceException<ProjectError>(ProjectError.InviteNotFound);
        var p = await ps.GetByIdAsync(inv.ProjectId, ct) ?? throw new ServiceException<ProjectError>(ProjectError.NotFound);
        await RequireInviteEmailMatchAsync(inv.Email, userId, ct);
        await ps.AcceptInviteAsync(inv, p, userId, ct);
        return p;
    }

    /// <summary>Tham gia project bằng id lời mời.</summary>
    public async Task<Project> JoinByInviteIdAsync(string slug, Guid projectId, Guid inviteId, Guid userId, CancellationToken ct)
    {
        var p = (await GetWithRoleAsync(slug, projectId, userId, ct)).Project;
        var inv = await ps.GetInviteByIdAsync(inviteId, ct);
        if (inv is null || inv.ProjectId != p.Id || inv.Accepted)
        {
            throw new ServiceException<ProjectError>(ProjectError.InviteNotFound);
        }
        await RequireInviteEmailMatchAsync(inv.Email, userId, ct);
        await ps.AcceptInviteAsync(inv, p, userId, ct);
        return p;
    }

    /// <summary>Liệt kê lời mời đang chờ của người dùng trong workspace.</summary>
    public async Task<IReadOnlyList<ProjectInvite>> ListUserInvitationsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, _) = await WorkspaceAsync(slug, userId, ct);
        var u = await users.GetByIdAsync(userId, ct);
        if (u?.Email is null)
        {
            return [];
        }
        return (await ps.ListPendingInvitesByEmailAsync(u.Email, ct)).Where(i => i.WorkspaceId == w.Id).ToList();
    }
}
