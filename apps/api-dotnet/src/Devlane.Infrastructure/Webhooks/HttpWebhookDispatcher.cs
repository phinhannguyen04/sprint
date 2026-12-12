using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Devlane.Application.Messaging;
using Devlane.Application.Webhooks;

namespace Devlane.Infrastructure.Webhooks;

/// <summary>Port of Go service/webhook_delivery.go: HMAC-SHA256 signature, 3 attempts, SSRF-guarded dial, no redirects.</summary>
public sealed class HttpWebhookDispatcher : IWebhookDispatcher
{
    private const int MaxAttempts = 3;
    private const int MaxResponseLog = 4096;
    private readonly HttpClient _http;
    private readonly IWebhookLogSink _sink;
    private readonly ILogger<HttpWebhookDispatcher> _log;

    /// <summary>Khởi tạo dispatcher với HttpClient chặn địa chỉ nội bộ.</summary>
    public HttpWebhookDispatcher(IWebhookLogSink sink, ILogger<HttpWebhookDispatcher> log)
    {
        _sink = sink;
        _log = log;
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.Zero,
            ConnectCallback = SafeConnectAsync,
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
    }

    /// <summary>"sha256=" + hex(HMAC-SHA256(secret, body)), or "" when secret is blank.</summary>
    public static string Sign(string? secret, byte[] body)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return "";
        }
        return "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body)).ToLowerInvariant();
    }

    /// <inheritdoc />
    public async Task DeliverAsync(WebhookPayload p, CancellationToken ct = default)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(p.Payload ?? new Dictionary<string, object?>());
        var sig = Sign(p.Secret, body);
        var deliveryId = Guid.NewGuid().ToString(); // stable across retries
        string status = "", respHeaders = "", respBody = "";
        Exception? last = null;
        var attempts = 0;
        while (attempts < MaxAttempts)
        {
            attempts++;
            (status, respHeaders, respBody, last) = await DeliverOnceAsync(p, body, sig, deliveryId, ct);
            if (last is null && status.StartsWith('2'))
            {
                break;
            }
            if (attempts < MaxAttempts)
            {
                await Task.Delay(attempts * 500, ct);
            }
        }

        if (status == "" && last is not null)
        {
            status = "error: " + last.Message;
        }
        var reqHeaders = "Content-Type: application/json\nX-Devlane-Event: " + p.Event + "\nX-Devlane-Delivery: " + deliveryId;
        if (sig != "")
        {
            reqHeaders += "\nX-Devlane-Signature: " + sig;
        }
        if (Guid.TryParse(p.WebhookId, out _) && Guid.TryParse(p.WorkspaceId, out _))
        {
            try
            {
                await _sink.WriteAsync(new WebhookDeliveryRecord
                {
                    WebhookId = p.WebhookId!,
                    WorkspaceId = p.WorkspaceId!,
                    EventType = p.Event,
                    RequestHeaders = reqHeaders,
                    RequestBody = Encoding.UTF8.GetString(body),
                    ResponseStatus = status,
                    ResponseHeaders = respHeaders,
                    ResponseBody = respBody,
                    RetryCount = attempts - 1,
                }, ct);
            }
            catch (Exception ex)
            {
                _log.LogWarning("webhook log write: {Error}", ex.Message);
            }
        }
        // Delivery is best-effort: failures are recorded, not retried by the queue.
    }

    /// <summary>Gửi webhook một lần và trả về kết quả.</summary>
    private async Task<(string, string, string, Exception?)> DeliverOnceAsync(WebhookPayload p, byte[] body, string sig, string deliveryId, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, p.Url) { Content = new ByteArrayContent(body) };
            req.Content.Headers.ContentType = new("application/json");
            req.Headers.TryAddWithoutValidation("User-Agent", "Devlane-Webhook/v1");
            req.Headers.TryAddWithoutValidation("X-Devlane-Event", p.Event);
            req.Headers.TryAddWithoutValidation("X-Devlane-Delivery", deliveryId);
            if (sig != "")
            {
                req.Headers.TryAddWithoutValidation("X-Devlane-Signature", sig);
            }
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            var buf = new byte[MaxResponseLog];
            await using var s = await resp.Content.ReadAsStreamAsync(ct);
            var n = 0;
            int r;
            while (n < buf.Length && (r = await s.ReadAsync(buf.AsMemory(n), ct)) > 0)
            {
                n += r;
            }
            var hdrs = new StringBuilder();
            foreach (var h in resp.Headers.Concat(resp.Content.Headers))
            {
                hdrs.Append(h.Key).Append(": ").Append(string.Join(",", h.Value)).Append('\n');
            }
            return (((int)resp.StatusCode).ToString(), hdrs.ToString(), Encoding.UTF8.GetString(buf, 0, n), null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return ("", "", "", ex);
        }
    }

    /// <summary>Chỉ kết nối tới địa chỉ IP công khai để chống SSRF.</summary>
    private static async ValueTask<Stream> SafeConnectAsync(SocketsHttpConnectionContext ctx, CancellationToken ct)
    {
        var host = ctx.DnsEndPoint.Host;
        var ips = await Dns.GetHostAddressesAsync(host, ct);
        if (ips.Length == 0)
        {
            throw new HttpRequestException($"webhook target {host} did not resolve");
        }
        foreach (var ip in ips)
        {
            if (!IsPublicIp(ip))
            {
                throw new HttpRequestException($"webhook target {host} resolves to a non-public address");
            }
        }
        var sock = new Socket(ips[0].AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            await sock.ConnectAsync(new IPEndPoint(ips[0], ctx.DnsEndPoint.Port), cts.Token); // dial the exact IP we validated
            return new NetworkStream(sock, ownsSocket: true);
        }
        catch
        {
            sock.Dispose();
            throw;
        }
    }

    // ---- SSRF helpers (port of isPublicIP / validWebhookURL) ----

    private static readonly (IPAddress Net, int Bits)[] NonPublic =
    [
        (IPAddress.Parse("0.0.0.0"), 8), (IPAddress.Parse("100.64.0.0"), 10), (IPAddress.Parse("192.0.0.0"), 24),
        (IPAddress.Parse("192.0.2.0"), 24), (IPAddress.Parse("198.18.0.0"), 15), (IPAddress.Parse("198.51.100.0"), 24),
        (IPAddress.Parse("203.0.113.0"), 24), (IPAddress.Parse("240.0.0.0"), 4),
        (IPAddress.Parse("100::"), 64), (IPAddress.Parse("2001:db8::"), 32), (IPAddress.Parse("2001::"), 32),
        (IPAddress.Parse("2001:2::"), 48), (IPAddress.Parse("64:ff9b:1::"), 48), (IPAddress.Parse("2001:10::"), 28),
        (IPAddress.Parse("2001:20::"), 28), (IPAddress.Parse("fec0::"), 10),
        // v4 private/loopback/link-local ranges (Go's netip.IsPrivate/IsLoopback/IsLinkLocal)
        (IPAddress.Parse("10.0.0.0"), 8), (IPAddress.Parse("172.16.0.0"), 12), (IPAddress.Parse("192.168.0.0"), 16),
        (IPAddress.Parse("127.0.0.0"), 8), (IPAddress.Parse("169.254.0.0"), 16), (IPAddress.Parse("224.0.0.0"), 4),
        (IPAddress.Parse("fc00::"), 7), (IPAddress.Parse("fe80::"), 10), (IPAddress.Parse("ff00::"), 8),
    ];

    /// <summary>Kiểm tra địa chỉ IP có thuộc dải mạng cho trước hay không.</summary>
    private static bool InPrefix(IPAddress ip, IPAddress net, int bits)
    {
        if (ip.AddressFamily != net.AddressFamily)
        {
            return false;
        }
        var a = ip.GetAddressBytes();
        var b = net.GetAddressBytes();
        var full = bits / 8;
        var rem = bits % 8;
        for (var i = 0; i < full; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        if (rem == 0)
        {
            return true;
        }
        var mask = (byte)(0xFF << (8 - rem));
        return (a[full] & mask) == (b[full] & mask);
    }

    /// <summary>Kiểm tra địa chỉ IP có phải địa chỉ công khai hay không.</summary>
    public static bool IsPublicIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            return IsPublicIp(ip.MapToIPv4());
        }
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = ip.GetAddressBytes();
            if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.IPv6Any))
            {
                return false;
            }
            // IPv4-compatible (::/96), NAT64 64:ff9b::/96, 6to4 2002::/16 embed an IPv4 address: judge that.
            if (InPrefix(ip, IPAddress.IPv6Any, 96) || InPrefix(ip, IPAddress.Parse("64:ff9b::"), 96))
            {
                return IsPublicIp(new IPAddress(b[12..16]));
            }
            if (b[0] == 0x20 && b[1] == 0x02)
            {
                return IsPublicIp(new IPAddress(b[2..6]));
            }
        }
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
        {
            return false;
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

    /// <summary>http(s) URL with a host that isn't a literal non-public IP (hostnames are checked at connect time).</summary>
    public static bool ValidWebhookUrl(string raw)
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
        if (IPAddress.TryParse(host, out var ip) && !IsPublicIp(ip))
        {
            return false;
        }
        return true;
    }
}
