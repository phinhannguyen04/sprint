using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Devlane.Api.Models;
using Devlane.Api.Services;
using Devlane.Api.Stores;

namespace Devlane.Api.Features.WorkspaceExtras;

public enum ExError { InviteNotFound, MemberNotFound, InvalidRole, TokenNotFound, WebhookNotFound, WebhookBadUrl, WebhookForbidden, WebhookWorkspace }
public sealed class ExtrasException(ExError code) : Exception(code.ToString()) { public ExError Code { get; } = code; }

/// <summary>User API tokens and workspace service tokens (Go: ApiTokenStore + WorkspaceService token methods).</summary>
public sealed class ApiTokenService(ApiTokenStore tokens, WorkspaceStore ws)
{
    public Task<IReadOnlyList<ApiToken>> ListMineAsync(Guid userId, CancellationToken ct) => tokens.ListByUserAsync(userId, ct);

    public Task<string> CreateMineAsync(Guid userId, string label, string? description, DateTime? expiredAt, CancellationToken ct) =>
        tokens.CreateAsync(userId, null, label, description, expiredAt, ct);

    public async Task<bool> RevokeMineAsync(Guid id, Guid userId, CancellationToken ct) => await tokens.DeleteAsync(id, userId, ct);

    /// <summary>NotFound for an unknown slug; Forbidden for non-members and non-admins (Go: requireAdmin).</summary>
    private async Task<Workspace> AdminWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new WorkspaceException(WsError.NotFound);
        var role = await ws.GetMemberRoleAsync(w.Id, userId, ct);
        if (role is null || role < Roles.Admin) throw new WorkspaceException(WsError.Forbidden);
        return w;
    }

    public async Task<IReadOnlyList<ApiToken>> ListWorkspaceAsync(string slug, Guid userId, CancellationToken ct) =>
        await tokens.ListByWorkspaceAsync((await AdminWorkspaceAsync(slug, userId, ct)).Id, ct);

    public async Task<string> CreateWorkspaceAsync(string slug, Guid userId, string label, string? description, DateTime? expiredAt, CancellationToken ct)
    {
        var w = await AdminWorkspaceAsync(slug, userId, ct);
        return await tokens.CreateAsync(userId, w.Id, label, description, expiredAt, ct);
    }

    public async Task RevokeWorkspaceAsync(string slug, Guid tokenId, Guid userId, CancellationToken ct)
    {
        var w = await AdminWorkspaceAsync(slug, userId, ct);
        if (!await tokens.DeleteByWorkspaceAsync(tokenId, w.Id, ct)) throw new ExtrasException(ExError.TokenNotFound);
    }
}

/// <summary>Remaining workspace member routes and invitations (Go: WorkspaceService).</summary>
public sealed class MemberInviteService(WorkspaceService wsSvc, MemberInviteStore store, WorkspaceStore ws, UserStore users, IInviteMailer mailer)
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
            Id = Guid.NewGuid(), WorkspaceId = w.Id, Email = email.Trim().ToLowerInvariant(),
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(), Role = role, CreatedById = userId,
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

public sealed record WebhookInput(string? Url, bool? IsActive, bool? Project, bool? Issue, bool? Module, bool? Cycle, bool? IssueComment);

/// <summary>Port of service.WebhookService CRUD + logs (delivery/dispatch is another feature's job).</summary>
public sealed class WebhookService(WebhookStore hooks, WorkspaceStore ws)
{
    private async Task<Workspace> RequireAdminAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new ExtrasException(ExError.WebhookWorkspace);
        var role = await ws.GetMemberRoleAsync(w.Id, userId, ct);
        if (role is null || role < Roles.Admin) throw new ExtrasException(ExError.WebhookForbidden);
        return w;
    }

    public async Task<IReadOnlyList<Webhook>> ListAsync(string slug, Guid userId, CancellationToken ct) =>
        await hooks.ListByWorkspaceAsync((await RequireAdminAsync(slug, userId, ct)).Id, ct);

    public async Task<Webhook> CreateAsync(string slug, Guid userId, WebhookInput i, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        if (!ValidUrl(i.Url ?? "")) throw new ExtrasException(ExError.WebhookBadUrl);
        var h = new Webhook
        {
            Id = Guid.NewGuid(), Url = i.Url!.Trim(), SecretKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant(),
            IsActive = i.IsActive ?? true, Project = i.Project ?? false, Issue = i.Issue ?? true, Module = i.Module ?? false,
            Cycle = i.Cycle ?? false, IssueComment = i.IssueComment ?? false, Version = "v1", WorkspaceId = w.Id,
            CreatedById = userId, UpdatedById = userId,
        };
        await hooks.CreateAsync(h, ct);
        return h;
    }

    private async Task<Webhook> LoadAsync(Workspace w, Guid id, CancellationToken ct) =>
        await hooks.GetByIdAsync(w.Id, id, ct) ?? throw new ExtrasException(ExError.WebhookNotFound);

    public async Task<Webhook> UpdateAsync(string slug, Guid userId, Guid id, WebhookInput i, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        var h = await LoadAsync(w, id, ct);
        if (!string.IsNullOrWhiteSpace(i.Url))
        {
            if (!ValidUrl(i.Url)) throw new ExtrasException(ExError.WebhookBadUrl);
            h.Url = i.Url.Trim();
        }
        if (i.IsActive is { } a) h.IsActive = a;
        if (i.Project is { } p) h.Project = p;
        if (i.Issue is { } iss) h.Issue = iss;
        if (i.Module is { } m) h.Module = m;
        if (i.Cycle is { } cy) h.Cycle = cy;
        if (i.IssueComment is { } ic) h.IssueComment = ic;
        h.UpdatedById = userId;
        await hooks.UpdateAsync(h, ct);
        return h;
    }

    public async Task DeleteAsync(string slug, Guid userId, Guid id, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        await LoadAsync(w, id, ct);
        await hooks.DeleteAsync(w.Id, id, ct);
    }

    public async Task<IReadOnlyList<WebhookLog>> ListLogsAsync(string slug, Guid userId, Guid id, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        await LoadAsync(w, id, ct);
        return await hooks.ListLogsAsync(id, 50, ct);
    }

    // ---- URL validation (Go: validWebhookURL / isPublicAddr) ----

    public static bool ValidUrl(string raw)
    {
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var u)) return false;
        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return false;
        if (string.IsNullOrEmpty(u.Host)) return false;
        var host = u.Host.Trim('[', ']');
        var zone = host.IndexOf('%');
        if (zone >= 0) host = host[..zone];
        return !(IPAddress.TryParse(host, out var ip) && !IsPublic(ip));
    }

    private static readonly (string Net, int Bits)[] NonPublic =
    [
        ("0.0.0.0", 8), ("100.64.0.0", 10), ("192.0.0.0", 24), ("192.0.2.0", 24), ("198.18.0.0", 15), ("198.51.100.0", 24),
        ("203.0.113.0", 24), ("240.0.0.0", 4), ("100::", 64), ("2001:db8::", 32), ("2001::", 32), ("2001:2::", 48),
        ("64:ff9b:1::", 48), ("2001:10::", 28), ("2001:20::", 28), ("fec0::", 10),
    ];

    private static bool InPrefix(IPAddress ip, string net, int bits)
    {
        var a = ip.GetAddressBytes(); var b = IPAddress.Parse(net).GetAddressBytes();
        if (a.Length != b.Length) return false;
        for (var i = 0; i < bits; i++)
            if (((a[i / 8] ^ b[i / 8]) & (0x80 >> (i % 8))) != 0) return false;
        return true;
    }

    private static bool IsPublic(IPAddress ip)
    {
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv4MappedToIPv6) return IsPublic(ip.MapToIPv4());
            var b = ip.GetAddressBytes();
            if (IPAddress.IPv6Any.Equals(ip) || IPAddress.IPv6Loopback.Equals(ip)) return false;
            if (InPrefix(ip, "::", 96) || InPrefix(ip, "::ffff:0:0:0", 96) || InPrefix(ip, "64:ff9b::", 96))
                return IsPublic(new IPAddress(b[12..16]));
            if (InPrefix(ip, "2002::", 16)) return IsPublic(new IPAddress(b[2..6]));
            if (ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || (b[0] & 0xFE) == 0xFC) return false; // fe80::/10, ff00::/8, fc00::/7
        }
        else
        {
            var b = ip.GetAddressBytes();
            if (IPAddress.IsLoopback(ip) || b[0] == 127 || b[0] == 10 || (b[0] == 172 && (b[1] & 0xF0) == 16) || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254) || b[0] >= 224) return false;
        }
        foreach (var (net, bits) in NonPublic)
            if (InPrefix(ip, net, bits)) return false;
        return true;
    }
}
