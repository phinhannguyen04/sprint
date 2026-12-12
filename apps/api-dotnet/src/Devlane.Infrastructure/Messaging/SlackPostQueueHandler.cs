using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Application.Common;
using Devlane.Application.Common.Security;
using Devlane.Application.Integrations;
using Devlane.Application.Messaging;

namespace Devlane.Infrastructure.Messaging;

public sealed class SlackPostQueueHandler(IIntegrationStore integrations, ILogger<SlackPostQueueHandler> log) : IQueueHandler
{
    private static readonly HttpClient Http = new();
    public string Queue => Queues.Slack;

    /// <inheritdoc />
    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskSlackPost)
        {
            return;
        }
        var p = doc.RootElement.GetProperty("payload").Deserialize<SlackPostPayload>()!;
        if (!Guid.TryParse(p.WorkspaceIntegrationId, out var wiId))
        {
            throw new InvalidOperationException("invalid workspace integration ID");
        }
        var wi = await integrations.GetWiByIdAsync(wiId, ct);
        var raw = wi is null ? null : ResponseValues.Object(wi.Config)?["bot_token"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        if (wi is null || string.IsNullOrEmpty(raw))
        {
            throw new InvalidOperationException("workspace integration not found or has no bot_token");
        }
        string token;
        try
        {
            token = InstanceCrypto.Decrypt(raw);
        }
        catch
        {
            token = "";
        }
        if (token == "")
        {
            throw new InvalidOperationException("failed to decrypt workspace integration bot token");
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));
        var payload = new Dictionary<string, object?> { ["channel"] = p.ChannelId, ["text"] = p.Text };
        if (p.Blocks is not null)
        {
            payload["blocks"] = p.Blocks;
        }
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/chat.postMessage")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await Http.SendAsync(req, cts.Token);
        var result = JsonNode.Parse(await resp.Content.ReadAsStringAsync(cts.Token)) as JsonObject;
        if (result?["ok"]?.GetValue<bool>() != true)
        {
            log.LogError("slack post failed channel={Channel} error={Error}", p.ChannelId, result?["error"]);
            throw new InvalidOperationException("slack chat.postMessage error: " + result?["error"]);
        }
        log.LogInformation("slack post succeeded channel={Channel}", p.ChannelId);
    }
}
