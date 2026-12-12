using System.Text.RegularExpressions;
using Devlane.Api.Models;
using Devlane.Api.Stores;

namespace Devlane.Api.Services;

public enum WsError { NotFound, Forbidden, SlugInvalid, SlugTaken }
public sealed class WorkspaceException(WsError code) : Exception(code.ToString()) { public WsError Code { get; } = code; }

/// <summary>Port of service.WorkspaceService (core CRUD + members listing).</summary>
public sealed partial class WorkspaceService(WorkspaceStore ws)
{
    [GeneratedRegex("^[a-z0-9][a-z0-9-]*[a-z0-9]$|^[a-z0-9]$")] private static partial Regex SlugRx();
    [GeneratedRegex("[^a-z0-9]+")] private static partial Regex NonSlugRx();

    public Task<IReadOnlyList<Workspace>> ListForUserAsync(Guid userId, CancellationToken ct) => ws.ListByMemberAsync(userId, ct);

    /// <summary>Non-members get Forbidden; handlers map both NotFound and Forbidden to 404 (don't leak existence).</summary>
    public async Task<Workspace> GetBySlugAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new WorkspaceException(WsError.NotFound);
        if (await ws.GetMemberRoleAsync(w.Id, userId, ct) is null) throw new WorkspaceException(WsError.Forbidden);
        return w;
    }

    /// <summary>Workspace plus the caller's role; throws NotFound/Forbidden like GetBySlugAsync. For use by other features.</summary>
    public async Task<(Workspace Workspace, short Role)> GetWithRoleAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new WorkspaceException(WsError.NotFound);
        var role = await ws.GetMemberRoleAsync(w.Id, userId, ct) ?? throw new WorkspaceException(WsError.Forbidden);
        return (w, role);
    }

    public async Task<Workspace> CreateAsync(string name, string? slug, string? orgSize, Guid ownerId, CancellationToken ct)
    {
        slug = (slug ?? "").Trim().ToLowerInvariant();
        if (slug == "")
        {
            slug = NonSlugRx().Replace(name.ToLowerInvariant(), "-").Trim('-');
            if (slug == "") slug = "workspace";
        }
        if (!SlugRx().IsMatch(slug)) throw new WorkspaceException(WsError.SlugInvalid);
        if (await ws.SlugExistsAsync(slug, null, ct)) throw new WorkspaceException(WsError.SlugTaken);
        orgSize = (orgSize ?? "").Trim();
        if (orgSize.Length > 50) orgSize = orgSize[..50];

        var w = new Workspace { Id = Guid.NewGuid(), Name = name, Slug = slug, OwnerId = ownerId, CreatedById = ownerId, OrganizationSize = orgSize };
        await ws.CreateWithOwnerAsync(w, ct);
        return w;
    }

    public async Task<Workspace> UpdateAsync(string slug, Guid userId, string? name, string? newSlug, string? logo, CancellationToken ct)
    {
        var w = await GetBySlugAsync(slug, userId, ct);
        await RequireAdminAsync(w.Id, userId, ct);
        if (name is not null) w.Name = name;
        if (logo is not null) w.Logo = logo;
        if (newSlug is not null)
        {
            var s = newSlug.Trim().ToLowerInvariant();
            if (!SlugRx().IsMatch(s)) throw new WorkspaceException(WsError.SlugInvalid);
            if (await ws.SlugExistsAsync(s, w.Id, ct)) throw new WorkspaceException(WsError.SlugTaken);
            w.Slug = s;
        }
        await ws.UpdateAsync(w, ct);
        return w;
    }

    public async Task DeleteAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await GetBySlugAsync(slug, userId, ct);
        if (w.OwnerId != userId) throw new WorkspaceException(WsError.Forbidden);
        await ws.SoftDeleteAsync(w.Id, ct);
    }

    public async Task<bool> SlugAvailableAsync(string slug, CancellationToken ct)
    {
        slug = slug.Trim().ToLowerInvariant();
        return SlugRx().IsMatch(slug) && !await ws.SlugExistsAsync(slug, null, ct);
    }

    public async Task<IReadOnlyList<WorkspaceMember>> ListMembersAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await GetBySlugAsync(slug, userId, ct);
        return await ws.ListMembersAsync(w.Id, ct);
    }

    private async Task RequireAdminAsync(Guid workspaceId, Guid userId, CancellationToken ct)
    {
        var role = await ws.GetMemberRoleAsync(workspaceId, userId, ct);
        if (role is null || role < Roles.Admin) throw new WorkspaceException(WsError.Forbidden);
    }
}
