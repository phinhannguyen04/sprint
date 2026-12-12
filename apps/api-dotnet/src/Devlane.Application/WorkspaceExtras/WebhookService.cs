using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Devlane.Application.Common;
using Devlane.Application.Workspaces;
using Devlane.Domain.Webhooks;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Quản lý webhook và nhật ký gửi; việc gửi do tính năng khác đảm nhận.</summary>
public sealed class WebhookService(IWebhookStore hooks, IWorkspaceStore ws)
{
    /// <summary>Bảo đảm người dùng là quản trị workspace trước khi thao tác webhook.</summary>
    private async Task<Workspace> RequireAdminAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new ServiceException<ExError>(ExError.WebhookWorkspace);
        var role = await ws.GetMemberRoleAsync(w.Id, userId, ct);
        if (role is null || role < Roles.Admin)
        {
            throw new ServiceException<ExError>(ExError.WebhookForbidden);
        }
        return w;
    }

    /// <summary>Liệt kê webhook của workspace.</summary>
    public async Task<IReadOnlyList<Webhook>> ListAsync(string slug, Guid userId, CancellationToken ct) =>
        await hooks.ListByWorkspaceAsync((await RequireAdminAsync(slug, userId, ct)).Id, ct);

    /// <summary>Tạo webhook mới sau khi kiểm tra URL.</summary>
    public async Task<Webhook> CreateAsync(string slug, Guid userId, WebhookInput i, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        if (!ValidUrl(i.Url ?? ""))
        {
            throw new ServiceException<ExError>(ExError.WebhookBadUrl);
        }
        var h = new Webhook
        {
            Id = Guid.NewGuid(),
            Url = i.Url!.Trim(),
            SecretKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant(),
            IsActive = i.IsActive ?? true,
            Project = i.Project ?? false,
            Issue = i.Issue ?? true,
            Module = i.Module ?? false,
            Cycle = i.Cycle ?? false,
            IssueComment = i.IssueComment ?? false,
            Version = "v1",
            WorkspaceId = w.Id,
            CreatedById = userId,
            UpdatedById = userId,
        };
        await hooks.CreateAsync(h, ct);
        return h;
    }

    /// <summary>Lấy webhook của workspace; ném lỗi nếu không tìm thấy.</summary>
    private async Task<Webhook> LoadAsync(Workspace w, Guid id, CancellationToken ct) =>
        await hooks.GetByIdAsync(w.Id, id, ct) ?? throw new ServiceException<ExError>(ExError.WebhookNotFound);

    /// <summary>Cập nhật webhook.</summary>
    public async Task<Webhook> UpdateAsync(string slug, Guid userId, Guid id, WebhookInput i, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        var h = await LoadAsync(w, id, ct);
        if (!string.IsNullOrWhiteSpace(i.Url))
        {
            if (!ValidUrl(i.Url))
            {
                throw new ServiceException<ExError>(ExError.WebhookBadUrl);
            }
            h.Url = i.Url.Trim();
        }
        if (i.IsActive is { } a)
        {
            h.IsActive = a;
        }
        if (i.Project is { } p)
        {
            h.Project = p;
        }
        if (i.Issue is { } iss)
        {
            h.Issue = iss;
        }
        if (i.Module is { } m)
        {
            h.Module = m;
        }
        if (i.Cycle is { } cy)
        {
            h.Cycle = cy;
        }
        if (i.IssueComment is { } ic)
        {
            h.IssueComment = ic;
        }
        h.UpdatedById = userId;
        await hooks.UpdateAsync(h, ct);
        return h;
    }

    /// <summary>Xoá webhook.</summary>
    public async Task DeleteAsync(string slug, Guid userId, Guid id, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        await LoadAsync(w, id, ct);
        await hooks.DeleteAsync(w.Id, id, ct);
    }

    /// <summary>Liệt kê 50 nhật ký gửi gần nhất của webhook.</summary>
    public async Task<IReadOnlyList<WebhookLog>> ListLogsAsync(string slug, Guid userId, Guid id, CancellationToken ct)
    {
        var w = await RequireAdminAsync(slug, userId, ct);
        await LoadAsync(w, id, ct);
        return await hooks.ListLogsAsync(id, 50, ct);
    }

    // ---- Kiểm tra URL: chỉ cho địa chỉ công khai ----

    /// <summary>Kiểm tra URL webhook hợp lệ và không trỏ vào địa chỉ nội bộ.</summary>
    public static bool ValidUrl(string raw)
    {
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var u))
        {
            return false;
        }
        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }
        if (string.IsNullOrEmpty(u.Host))
        {
            return false;
        }
        var host = u.Host.Trim('[', ']');
        var zone = host.IndexOf('%');
        if (zone >= 0)
        {
            host = host[..zone];
        }
        return !(IPAddress.TryParse(host, out var ip) && !IsPublic(ip));
    }

    private static readonly (string Net, int Bits)[] NonPublic =
    [
        ("0.0.0.0", 8), ("100.64.0.0", 10), ("192.0.0.0", 24), ("192.0.2.0", 24), ("198.18.0.0", 15), ("198.51.100.0", 24),
        ("203.0.113.0", 24), ("240.0.0.0", 4), ("100::", 64), ("2001:db8::", 32), ("2001::", 32), ("2001:2::", 48),
        ("64:ff9b:1::", 48), ("2001:10::", 28), ("2001:20::", 28), ("fec0::", 10),
    ];

    /// <summary>Kiểm tra địa chỉ IP có thuộc dải mạng cho trước hay không.</summary>
    private static bool InPrefix(IPAddress ip, string net, int bits)
    {
        var a = ip.GetAddressBytes();
        var b = IPAddress.Parse(net).GetAddressBytes();
        if (a.Length != b.Length)
        {
            return false;
        }
        for (var i = 0; i < bits; i++)
        {
            if (((a[i / 8] ^ b[i / 8]) & (0x80 >> (i % 8))) != 0)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Kiểm tra địa chỉ IP có phải địa chỉ công khai hay không.</summary>
    private static bool IsPublic(IPAddress ip)
    {
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv4MappedToIPv6)
            {
                return IsPublic(ip.MapToIPv4());
            }
            var b = ip.GetAddressBytes();
            if (IPAddress.IPv6Any.Equals(ip) || IPAddress.IPv6Loopback.Equals(ip))
            {
                return false;
            }
            if (InPrefix(ip, "::", 96) || InPrefix(ip, "::ffff:0:0:0", 96) || InPrefix(ip, "64:ff9b::", 96))
            {
                return IsPublic(new IPAddress(b[12..16]));
            }
            if (InPrefix(ip, "2002::", 16))
            {
                return IsPublic(new IPAddress(b[2..6]));
            }
            if (ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || (b[0] & 0xFE) == 0xFC)
            {
                return false; // fe80::/10, ff00::/8, fc00::/7
            }
        }
        else
        {
            var b = ip.GetAddressBytes();
            if (IPAddress.IsLoopback(ip) || b[0] == 127 || b[0] == 10 || (b[0] == 172 && (b[1] & 0xF0) == 16) || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254) || b[0] >= 224)
            {
                return false;
            }
        }
        foreach (var (net, bits) in NonPublic)
        {
            if (InPrefix(ip, net, bits))
            {
                return false;
            }
        }
        return true;
    }
}
