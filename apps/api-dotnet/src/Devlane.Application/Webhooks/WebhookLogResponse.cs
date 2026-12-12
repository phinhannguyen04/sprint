using System.Text.Json.Serialization;

namespace Devlane.Application.Webhooks;

/// <summary>Dữ liệu trả về của lần gửi webhook.</summary>
public sealed record WebhookLogResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("webhook_id")]
    public Guid WebhookId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("event_type")]
    public string EventType { get; init; } = null!;

    [JsonPropertyName("request_method")]
    public string RequestMethod { get; init; } = null!;

    [JsonPropertyName("request_headers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequestHeaders { get; init; }

    [JsonPropertyName("request_body")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequestBody { get; init; }

    [JsonPropertyName("response_status")]
    public string ResponseStatus { get; init; } = null!;

    [JsonPropertyName("response_headers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResponseHeaders { get; init; }

    [JsonPropertyName("response_body")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResponseBody { get; init; }

    [JsonPropertyName("retry_count")]
    public int RetryCount { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }
}
