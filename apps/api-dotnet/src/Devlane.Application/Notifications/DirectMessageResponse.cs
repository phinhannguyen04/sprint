using System.Text.Json.Serialization;

namespace Devlane.Application.Notifications;

/// <summary>Dữ liệu trả về của tin nhắn trực tiếp.</summary>
public sealed record DirectMessageResponse
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = null!;

    [JsonPropertyName("workspace_id")]
    public string WorkspaceId { get; init; } = null!;

    [JsonPropertyName("sender_id")]
    public string SenderId { get; init; } = null!;

    [JsonPropertyName("receiver_id")]
    public string ReceiverId { get; init; } = null!;

    [JsonPropertyName("body")]
    public string Body { get; init; } = null!;

    [JsonPropertyName("read_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? ReadAt { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }
}
