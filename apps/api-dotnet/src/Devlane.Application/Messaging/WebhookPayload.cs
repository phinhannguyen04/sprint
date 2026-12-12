using System.Text.Json.Serialization;

namespace Devlane.Application.Messaging;

public sealed class WebhookPayload
{
    [JsonPropertyName("webhook_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? WebhookId { get; set; }
    [JsonPropertyName("workspace_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? WorkspaceId { get; set; }
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("secret"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Secret { get; set; }
    [JsonPropertyName("event")] public string Event { get; set; } = "";
    [JsonPropertyName("payload")] public Dictionary<string, object?>? Payload { get; set; }
}
