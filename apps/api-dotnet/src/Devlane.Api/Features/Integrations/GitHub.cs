using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Devlane.Api.Features.Integrations;

// ---------------------------------------------------------------- payload DTOs (port of internal/github/events.go)

public sealed class GhAccount
{
    [JsonPropertyName("login")] public string Login { get; set; } = "";
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("avatar_url")] public string AvatarUrl { get; set; } = "";
}

public sealed class GhInstallation
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("account")] public GhAccount Account { get; set; } = new();
}

public sealed class GhRepoOwner
{
    [JsonPropertyName("login")] public string Login { get; set; } = "";
    [JsonPropertyName("id")] public long Id { get; set; }
}

public sealed class GhRepoLite
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("owner")] public GhRepoOwner Owner { get; set; } = new();
}

public sealed class GhBranch
{
    [JsonPropertyName("ref")] public string Ref { get; set; } = "";
    [JsonPropertyName("sha")] public string Sha { get; set; } = "";
}

public sealed class GhPullRequest
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("state")] public string State { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("body")] public string? Body { get; set; }
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("merged")] public bool Merged { get; set; }
    [JsonPropertyName("merged_at")] public DateTime? MergedAt { get; set; }
    [JsonPropertyName("closed_at")] public DateTime? ClosedAt { get; set; }
    [JsonPropertyName("user")] public GhAccount User { get; set; } = new();
    [JsonPropertyName("head")] public GhBranch Head { get; set; } = new();
    [JsonPropertyName("base")] public GhBranch Base { get; set; } = new();

    public string EffectiveState() => Merged ? "merged" : State == "closed" ? "closed" : "open";
}

public sealed class GhPullRequestEvent
{
    [JsonPropertyName("action")] public string Action { get; set; } = "";
    [JsonPropertyName("pull_request")] public GhPullRequest PullRequest { get; set; } = new();
    [JsonPropertyName("repository")] public GhRepoLite Repository { get; set; } = new();
    [JsonPropertyName("installation")] public GhInstallation? Installation { get; set; }
}

public sealed class GhPushCommit
{
    [JsonPropertyName("message")] public string Message { get; set; } = "";
}

public sealed class GhPushEvent
{
    [JsonPropertyName("ref")] public string Ref { get; set; } = "";
    [JsonPropertyName("created")] public bool Created { get; set; }
    [JsonPropertyName("deleted")] public bool Deleted { get; set; }
    [JsonPropertyName("commits")] public List<GhPushCommit> Commits { get; set; } = [];
    [JsonPropertyName("repository")] public GhRepoLite Repository { get; set; } = new();
    [JsonPropertyName("installation")] public GhInstallation? Installation { get; set; }
    [JsonPropertyName("sender")] public GhAccount Sender { get; set; } = new();
}

public sealed class GhIssueLite
{
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("pull_request")] public JsonElement? PullRequest { get; set; }
    public bool IsPullRequest => PullRequest is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined };
}

public sealed class GhIssueComment
{
    [JsonPropertyName("body")] public string Body { get; set; } = "";
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("user")] public GhAccount User { get; set; } = new();
}

public sealed class GhIssueCommentEvent
{
    [JsonPropertyName("issue")] public GhIssueLite Issue { get; set; } = new();
    [JsonPropertyName("comment")] public GhIssueComment Comment { get; set; } = new();
    [JsonPropertyName("repository")] public GhRepoLite Repository { get; set; } = new();
    [JsonPropertyName("installation")] public GhInstallation? Installation { get; set; }
}

public sealed class GhInstallationEvent
{
    [JsonPropertyName("action")] public string Action { get; set; } = "";
    [JsonPropertyName("installation")] public GhInstallation Installation { get; set; } = new();
}

public sealed class GhInstallationReposEvent
{
    [JsonPropertyName("installation")] public GhInstallation Installation { get; set; } = new();
    [JsonPropertyName("repositories_added")] public List<GhRepoLite>? Added { get; set; }
    [JsonPropertyName("repositories_removed")] public List<GhRepoLite>? Removed { get; set; }
}

public sealed class GhRepository
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("node_id")] public string NodeId { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
    [JsonPropertyName("private")] public bool Private { get; set; }
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("owner")] public GhAccount Owner { get; set; } = new();
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("default_branch")] public string DefaultBranch { get; set; } = "";
    [JsonPropertyName("updated_at")] public DateTime UpdatedAt { get; set; }
}

// ---------------------------------------------------------------- reference parsing (port of refparse.go)

public sealed record IssueRef(string Identifier, int Number, bool Closes)
{
    public override string ToString() => Identifier + "-" + Number;
}

public static partial class RefParse
{
    private static readonly HashSet<string> Closing =
    [
        "close", "closes", "closed", "fix", "fixes", "fixed", "resolve", "resolves", "resolved", "complete", "completes", "completed",
    ];

    [GeneratedRegex(@"\b([A-Z][A-Z0-9]{0,6})-(\d{1,9})\b", RegexOptions.IgnoreCase)] private static partial Regex RefRx();
    [GeneratedRegex(@"(?:^|[/_-])([A-Z][A-Z0-9]{0,6})-(\d{1,9})(?:[/_-]|$)", RegexOptions.IgnoreCase)] private static partial Regex BranchRx();

    public static List<IssueRef> ExtractRefs(string? text)
    {
        var o = new List<IssueRef>();
        if (string.IsNullOrEmpty(text)) return o;
        var seen = new Dictionary<string, int>();
        foreach (Match m in RefRx().Matches(text))
        {
            var ident = m.Groups[1].Value.ToUpperInvariant();
            if (!int.TryParse(m.Groups[2].Value, out var num) || num <= 0) continue;
            var identStart = m.Groups[1].Index;
            var back = Math.Max(0, identStart - 16);
            var closes = ClosingBefore(text[back..identStart].ToLowerInvariant());
            var key = ident + "-" + num;
            if (seen.TryGetValue(key, out var idx))
            {
                if (closes && !o[idx].Closes) o[idx] = o[idx] with { Closes = true };
                continue;
            }
            seen[key] = o.Count;
            o.Add(new IssueRef(ident, num, closes));
        }
        return o;
    }

    private static bool ClosingBefore(string s)
    {
        var end = s.Length;
        while (end > 0 && !IsLetter(s[end - 1])) end--;
        if (end == 0) return false;
        var start = end;
        while (start > 0 && IsLetter(s[start - 1])) start--;
        return Closing.Contains(s[start..end]);
    }

    private static bool IsLetter(char b) => (b >= 'a' && b <= 'z') || (b >= 'A' && b <= 'Z');

    public static List<IssueRef> ExtractRefsFromBranch(string? branch)
    {
        var o = new List<IssueRef>();
        if (string.IsNullOrEmpty(branch)) return o;
        var seen = new HashSet<string>();
        foreach (Match m in BranchRx().Matches(branch))
        {
            var ident = m.Groups[1].Value.ToUpperInvariant();
            if (!int.TryParse(m.Groups[2].Value, out var num) || num <= 0) continue;
            if (seen.Add(ident + "-" + num)) o.Add(new IssueRef(ident, num, false));
        }
        return o;
    }

    public static List<IssueRef> MergeRefs(params IEnumerable<IssueRef>[] lists)
    {
        var o = new List<IssueRef>();
        var seen = new Dictionary<string, int>();
        foreach (var l in lists)
            foreach (var r in l)
            {
                var key = r.Identifier + "-" + r.Number;
                if (seen.TryGetValue(key, out var idx))
                {
                    if (r.Closes && !o[idx].Closes) o[idx] = o[idx] with { Closes = true };
                    continue;
                }
                seen[key] = o.Count;
                o.Add(r);
            }
        return o;
    }
}

// ---------------------------------------------------------------- webhook signature (port of github/webhook.go)

public static class GitHubSignature
{
    /// <summary>Null on success, otherwise the failure reason. An empty secret never validates.</summary>
    public static string? Verify(string secret, byte[] payload, string? header)
    {
        if (string.IsNullOrEmpty(secret)) return "github: webhook secret is not configured";
        if (string.IsNullOrEmpty(header)) return "github: missing X-Hub-Signature-256 header";
        const string prefix = "sha256=";
        if (!header.StartsWith(prefix, StringComparison.Ordinal)) return "github: signature header missing sha256= prefix";
        byte[] want;
        try { want = Convert.FromHexString(header[prefix.Length..]); }
        catch (FormatException) { return "github: signature header is not valid hex"; }
        var got = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload);
        return CryptographicOperations.FixedTimeEquals(want, got) ? null : "github: signature mismatch";
    }
}

// ---------------------------------------------------------------- GitHub App client (port of app.go / client.go / installations.go)

public sealed class GitHubAppAuth
{
    public long AppId { get; }
    private readonly RSA _key;

    private GitHubAppAuth(long appId, RSA key) { AppId = appId; _key = key; }

    /// <summary>Accepts RSA PKCS#1 ("BEGIN RSA PRIVATE KEY") or PKCS#8 PEM.</summary>
    public static GitHubAppAuth Create(long appId, string privateKeyPem)
    {
        if (appId <= 0) throw new ArgumentException("github: app id must be > 0");
        if (string.IsNullOrWhiteSpace(privateKeyPem)) throw new ArgumentException("github: private key is empty");
        var rsa = RSA.Create();
        try { rsa.ImportFromPem(privateKeyPem.Trim()); }
        catch (Exception e) when (e is ArgumentException or CryptographicException) { rsa.Dispose(); throw new ArgumentException("github: invalid PEM block"); }
        return new GitHubAppAuth(appId, rsa);
    }

    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Short-lived RS256 JWT (iat backdated 60s, exp +9min).</summary>
    public string Jwt(DateTime now)
    {
        var iat = new DateTimeOffset(now.AddSeconds(-60)).ToUnixTimeSeconds();
        var exp = new DateTimeOffset(now.AddMinutes(9)).ToUnixTimeSeconds();
        var header = B64(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
        var claims = B64(Encoding.UTF8.GetBytes($"{{\"iat\":{iat},\"exp\":{exp},\"iss\":{AppId}}}"));
        var signing = header + "." + claims;
        var sig = _key.SignData(Encoding.UTF8.GetBytes(signing), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return signing + "." + B64(sig);
    }
}

public sealed class GitHubClient
{
    private const string ApiBase = "https://api.github.com";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly GitHubAppAuth _app;
    private readonly ConcurrentDictionary<long, (string Token, DateTime Expires)> _tokens = new();

    public GitHubClient(GitHubAppAuth app) => _app = app;

    public void InvalidateInstallation(long installationId) => _tokens.TryRemove(installationId, out _);

    private static HttpRequestMessage Req(HttpMethod m, string url, string bearer)
    {
        var r = new HttpRequestMessage(m, url);
        r.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        r.Headers.TryAddWithoutValidation("User-Agent", "Devlane/1.0 (+https://github.com/Devlaner/devlane)");
        r.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        return r;
    }

    public async Task<string> InstallationTokenAsync(long installationId, CancellationToken ct)
    {
        if (_tokens.TryGetValue(installationId, out var t) && t.Expires - DateTime.UtcNow > TimeSpan.FromMinutes(5)) return t.Token;
        using var req = Req(HttpMethod.Post, $"{ApiBase}/app/installations/{installationId}/access_tokens", _app.Jwt(DateTime.UtcNow));
        using var resp = await Http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"github: installation token (status {(int)resp.StatusCode}): {body}");
        using var doc = JsonDocument.Parse(body);
        var token = doc.RootElement.GetProperty("token").GetString() ?? "";
        var expires = doc.RootElement.TryGetProperty("expires_at", out var e) && e.TryGetDateTime(out var d) ? d.ToUniversalTime() : DateTime.UtcNow.AddMinutes(50);
        _tokens[installationId] = (token, expires);
        return token;
    }

    private async Task<HttpResponseMessage> InstallationGetAsync(long installationId, string url, CancellationToken ct)
    {
        var token = await InstallationTokenAsync(installationId, ct);
        using var req = Req(HttpMethod.Get, url, token);
        return await Http.SendAsync(req, ct);
    }

    public async Task<(List<GhRepository> Repos, int Total)> ListInstallationRepositoriesAsync(long installationId, int page, int perPage, CancellationToken ct)
    {
        if (perPage <= 0 || perPage > 100) perPage = 30;
        if (page <= 0) page = 1;
        using var resp = await InstallationGetAsync(installationId, $"{ApiBase}/installation/repositories?per_page={perPage}&page={page}", ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"github: list installation repos (status {(int)resp.StatusCode}): {body}");
        using var doc = JsonDocument.Parse(body);
        var total = doc.RootElement.TryGetProperty("total_count", out var tc) ? tc.GetInt32() : 0;
        var repos = doc.RootElement.TryGetProperty("repositories", out var rs)
            ? rs.Deserialize<List<GhRepository>>() ?? [] : [];
        return (repos, total);
    }

    public async Task<GhInstallation> GetInstallationAsync(long installationId, CancellationToken ct)
    {
        using var req = Req(HttpMethod.Get, $"{ApiBase}/app/installations/{installationId}", _app.Jwt(DateTime.UtcNow));
        using var resp = await Http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"github: get installation (status {(int)resp.StatusCode}): {body}");
        return JsonSerializer.Deserialize<GhInstallation>(body) ?? new GhInstallation();
    }

    public async Task<GhPullRequest> GetPullRequestAsync(long installationId, string owner, string repo, int number, CancellationToken ct)
    {
        using var resp = await InstallationGetAsync(installationId, $"{ApiBase}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}/pulls/{number}", ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            throw new InvalidOperationException($"github: pull request {owner}/{repo}#{number} not found or not visible to the installation");
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"github: get pull request (status {(int)resp.StatusCode}): {body}");
        return JsonSerializer.Deserialize<GhPullRequest>(body) ?? new GhPullRequest();
    }
}
