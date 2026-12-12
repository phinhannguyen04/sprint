using System.Text.Json.Serialization;

namespace Devlane.Application.Webhooks;

/// <summary>Dữ liệu trả về của webhook (không kèm khoá ký).</summary>
public sealed record WebhookResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("url")]
    public string Url { get; init; } = null!;

    [JsonPropertyName("is_active")]
    public bool IsActive { get; init; }

    [JsonPropertyName("project")]
    public bool Project { get; init; }

    [JsonPropertyName("issue")]
    public bool Issue { get; init; }

    [JsonPropertyName("module")]
    public bool Module { get; init; }

    [JsonPropertyName("cycle")]
    public bool Cycle { get; init; }

    [JsonPropertyName("issue_comment")]
    public bool IssueComment { get; init; }

    [JsonPropertyName("is_internal")]
    public bool IsInternal { get; init; }

    [JsonPropertyName("version")]
    public string Version { get; init; } = null!;

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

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
