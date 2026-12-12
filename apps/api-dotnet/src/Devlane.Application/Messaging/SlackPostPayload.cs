using System.Text.Json.Serialization;

namespace Devlane.Application.Messaging;

public sealed class SlackPostPayload
{
    [JsonPropertyName("workspace_integration_id")] public string WorkspaceIntegrationId { get; set; } = "";
    [JsonPropertyName("channel_id")] public string ChannelId { get; set; } = "";
    [JsonPropertyName("text")] public string Text { get; set; } = "";
    [JsonPropertyName("blocks")] public object? Blocks { get; set; }
}
