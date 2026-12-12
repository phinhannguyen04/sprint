using System.Text.RegularExpressions;
using Devlane.Application.Common;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Workspaces;

/// <summary>Tạo, sửa, xoá workspace và liệt kê thành viên.</summary>
public sealed partial class WorkspaceService(IWorkspaceStore ws)
{
    /// <summary>Biểu thức chính quy kiểm tra slug hợp lệ.</summary>
    [GeneratedRegex("^[a-z0-9][a-z0-9-]*[a-z0-9]$|^[a-z0-9]$")] private static partial Regex SlugRx();
    /// <summary>Biểu thức chính quy tìm các ký tự không được phép trong slug.</summary>
    [GeneratedRegex("[^a-z0-9]+")] private static partial Regex NonSlugRx();

    /// <summary>Liệt kê workspace của người dùng.</summary>
    public Task<IReadOnlyList<Workspace>> ListForUserAsync(Guid userId, CancellationToken ct) => ws.ListByMemberAsync(userId, ct);

    /// <summary>Non-members get Forbidden; handlers map both NotFound and Forbidden to 404 (don't leak existence).</summary>
    public async Task<Workspace> GetBySlugAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new ServiceException<WsError>(WsError.NotFound);
        if (await ws.GetMemberRoleAsync(w.Id, userId, ct) is null)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        return w;
    }

    /// <summary>Workspace plus the caller's role; throws NotFound/Forbidden like GetBySlugAsync. For use by other features.</summary>
    public async Task<(Workspace Workspace, short Role)> GetWithRoleAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new ServiceException<WsError>(WsError.NotFound);
        var role = await ws.GetMemberRoleAsync(w.Id, userId, ct) ?? throw new ServiceException<WsError>(WsError.Forbidden);
        return (w, role);
    }

    /// <summary>Tạo workspace mới, tự sinh slug nếu không được cung cấp.</summary>
    public async Task<Workspace> CreateAsync(string name, string? slug, string? orgSize, Guid ownerId, CancellationToken ct)
    {
        slug = (slug ?? "").Trim().ToLowerInvariant();
        if (slug == "")
        {
            slug = NonSlugRx().Replace(name.ToLowerInvariant(), "-").Trim('-');
            if (slug == "")
            {
                slug = "workspace";
            }
        }
        if (!SlugRx().IsMatch(slug))
        {
            throw new ServiceException<WsError>(WsError.SlugInvalid);
        }
        if (await ws.SlugExistsAsync(slug, null, ct))
        {
            throw new ServiceException<WsError>(WsError.SlugTaken);
        }
        orgSize = (orgSize ?? "").Trim();
        if (orgSize.Length > 50)
        {
            orgSize = orgSize[..50];
        }

        var w = new Workspace { Id = Guid.NewGuid(), Name = name, Slug = slug, OwnerId = ownerId, CreatedById = ownerId, OrganizationSize = orgSize };
        await ws.CreateWithOwnerAsync(w, ct);
        return w;
    }

    /// <summary>Cập nhật tên, slug hoặc logo của workspace (chỉ quản trị).</summary>
    public async Task<Workspace> UpdateAsync(string slug, Guid userId, string? name, string? newSlug, string? logo, CancellationToken ct)
    {
        var w = await GetBySlugAsync(slug, userId, ct);
        await RequireAdminAsync(w.Id, userId, ct);
        if (name is not null)
        {
            w.Name = name;
        }
        if (logo is not null)
        {
            w.Logo = logo;
        }
        if (newSlug is not null)
        {
            var s = newSlug.Trim().ToLowerInvariant();
            if (!SlugRx().IsMatch(s))
            {
                throw new ServiceException<WsError>(WsError.SlugInvalid);
            }
            if (await ws.SlugExistsAsync(s, w.Id, ct))
            {
                throw new ServiceException<WsError>(WsError.SlugTaken);
            }
            w.Slug = s;
        }
        await ws.UpdateAsync(w, ct);
        return w;
    }

    /// <summary>Xoá workspace (chỉ chủ sở hữu).</summary>
    public async Task DeleteAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await GetBySlugAsync(slug, userId, ct);
        if (w.OwnerId != userId)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        await ws.SoftDeleteAsync(w.Id, ct);
    }

    /// <summary>Kiểm tra slug có hợp lệ và còn trống hay không.</summary>
    public async Task<bool> SlugAvailableAsync(string slug, CancellationToken ct)
    {
        slug = slug.Trim().ToLowerInvariant();
        return SlugRx().IsMatch(slug) && !await ws.SlugExistsAsync(slug, null, ct);
    }

    /// <summary>Liệt kê thành viên của workspace.</summary>
    public async Task<IReadOnlyList<WorkspaceMember>> ListMembersAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await GetBySlugAsync(slug, userId, ct);
        return await ws.ListMembersAsync(w.Id, ct);
    }

    /// <summary>Bảo đảm người dùng là quản trị workspace.</summary>
    private async Task RequireAdminAsync(Guid workspaceId, Guid userId, CancellationToken ct)
    {
        var role = await ws.GetMemberRoleAsync(workspaceId, userId, ct);
        if (role is null || role < Roles.Admin)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
    }
}
