using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using Devlane.Application.Integrations.GitHub;

namespace Devlane.Infrastructure.Integrations;

public sealed class GitHubClient : IGitHubClient
{
    private const string ApiBase = "https://api.github.com";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly GitHubAppAuth _app;
    private readonly ConcurrentDictionary<long, (string Token, DateTime Expires)> _tokens = new();

    /// <summary>Khởi tạo client với thông tin GitHub App.</summary>
    public GitHubClient(GitHubAppAuth app) => _app = app;

    /// <inheritdoc />
    public void InvalidateInstallation(long installationId) => _tokens.TryRemove(installationId, out _);

    /// <summary>Tạo request GitHub với header Accept và Bearer token.</summary>
    private static HttpRequestMessage Req(HttpMethod m, string url, string bearer)
    {
        var r = new HttpRequestMessage(m, url);
        r.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        r.Headers.TryAddWithoutValidation("User-Agent", "Devlane/1.0 (+https://github.com/Devlaner/devlane)");
        r.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        return r;
    }

    /// <summary>Lấy installation token, dùng lại bản cache khi còn hạn.</summary>
    public async Task<string> InstallationTokenAsync(long installationId, CancellationToken ct)
    {
        if (_tokens.TryGetValue(installationId, out var t) && t.Expires - DateTime.UtcNow > TimeSpan.FromMinutes(5))
        {
            return t.Token;
        }
        using var req = Req(HttpMethod.Post, $"{ApiBase}/app/installations/{installationId}/access_tokens", _app.Jwt(DateTime.UtcNow));
        using var resp = await Http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"github: installation token (status {(int)resp.StatusCode}): {body}");
        }
        using var doc = JsonDocument.Parse(body);
        var token = doc.RootElement.GetProperty("token").GetString() ?? "";
        var expires = doc.RootElement.TryGetProperty("expires_at", out var e) && e.TryGetDateTime(out var d) ? d.ToUniversalTime() : DateTime.UtcNow.AddMinutes(50);
        _tokens[installationId] = (token, expires);
        return token;
    }

    /// <summary>Gửi request GET bằng token của installation.</summary>
    private async Task<HttpResponseMessage> InstallationGetAsync(long installationId, string url, CancellationToken ct)
    {
        var token = await InstallationTokenAsync(installationId, ct);
        using var req = Req(HttpMethod.Get, url, token);
        return await Http.SendAsync(req, ct);
    }

    /// <inheritdoc />
    public async Task<(List<GhRepository> Repos, int Total)> ListInstallationRepositoriesAsync(long installationId, int page, int perPage, CancellationToken ct)
    {
        if (perPage <= 0 || perPage > 100)
        {
            perPage = 30;
        }
        if (page <= 0)
        {
            page = 1;
        }
        using var resp = await InstallationGetAsync(installationId, $"{ApiBase}/installation/repositories?per_page={perPage}&page={page}", ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"github: list installation repos (status {(int)resp.StatusCode}): {body}");
        }
        using var doc = JsonDocument.Parse(body);
        var total = doc.RootElement.TryGetProperty("total_count", out var tc) ? tc.GetInt32() : 0;
        var repos = doc.RootElement.TryGetProperty("repositories", out var rs)
            ? rs.Deserialize<List<GhRepository>>() ?? [] : [];
        return (repos, total);
    }

    /// <inheritdoc />
    public async Task<GhInstallation> GetInstallationAsync(long installationId, CancellationToken ct)
    {
        using var req = Req(HttpMethod.Get, $"{ApiBase}/app/installations/{installationId}", _app.Jwt(DateTime.UtcNow));
        using var resp = await Http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"github: get installation (status {(int)resp.StatusCode}): {body}");
        }
        return JsonSerializer.Deserialize<GhInstallation>(body) ?? new GhInstallation();
    }

    /// <inheritdoc />
    public async Task<GhPullRequest> GetPullRequestAsync(long installationId, string owner, string repo, int number, CancellationToken ct)
    {
        using var resp = await InstallationGetAsync(installationId, $"{ApiBase}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}/pulls/{number}", ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException($"github: pull request {owner}/{repo}#{number} not found or not visible to the installation");
        }
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"github: get pull request (status {(int)resp.StatusCode}): {body}");
        }
        return JsonSerializer.Deserialize<GhPullRequest>(body) ?? new GhPullRequest();
    }
}
