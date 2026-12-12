using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations;

/// <summary>Dữ liệu trả về của liên kết kênh Slack.</summary>
public sealed record SlackChannelLinkResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("workspace_integration_id")]
    public Guid WorkspaceIntegrationId { get; init; }

    [JsonPropertyName("project_id")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("channel_id")]
    public string ChannelId { get; init; } = null!;

    [JsonPropertyName("channel_name")]
    public string ChannelName { get; init; } = null!;

    [JsonPropertyName("events")]
    public JsonObject Events { get; init; } = null!;

    [JsonPropertyName("actor_id")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }

    [JsonPropertyName("created_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CreatedById { get; init; }

    [JsonPropertyName("updated_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? UpdatedById { get; init; }
}
