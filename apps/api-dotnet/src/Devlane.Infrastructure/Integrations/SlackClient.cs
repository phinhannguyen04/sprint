using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Devlane.Application.Integrations;

namespace Devlane.Infrastructure.Integrations;

public sealed class SlackClient : ISlackClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>Gửi request tới Slack API và phân tích JSON trả về.</summary>
    private static async Task<JsonObject> SendAsync(HttpMethod method, string url, string token, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await Http.SendAsync(req, ct);
        return JsonNode.Parse(await resp.Content.ReadAsStringAsync(ct)) as JsonObject ?? new JsonObject();
    }

    /// <inheritdoc />
    public Task<JsonObject> AuthTestAsync(string token, CancellationToken ct) =>
        SendAsync(HttpMethod.Post, "https://slack.com/api/auth.test", token, ct);

    /// <inheritdoc />
    public Task<JsonObject> ListChannelsAsync(string token, CancellationToken ct) =>
        SendAsync(HttpMethod.Get, "https://slack.com/api/conversations.list?types=public_channel,private_channel", token, ct);

    /// <inheritdoc />
    public async Task<string> ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/oauth.v2.access")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["code"] = code,
                ["redirect_uri"] = redirectUri,
            }),
        };
        req.Headers.TryAddWithoutValidation("Accept", "application/json");
        using var resp = await http.SendAsync(req, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if ((int)resp.StatusCode >= 400)
        {
            throw new InvalidOperationException("token exchange failed: " + text);
        }
        var o = JsonNode.Parse(text) as JsonObject;
        return o?["access_token"]?.GetValue<string>() ?? "";
    }
}
