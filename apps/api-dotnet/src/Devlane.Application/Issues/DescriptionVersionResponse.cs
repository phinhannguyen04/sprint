using System.Text.Json.Serialization;

namespace Devlane.Application.Issues;

/// <summary>Dữ liệu trả về của phiên bản mô tả.</summary>
public sealed record DescriptionVersionResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("issue_id")]
    public Guid IssueId { get; init; }

    [JsonPropertyName("description_html")]
    public string DescriptionHtml { get; init; } = null!;

    [JsonPropertyName("created_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CreatedById { get; init; }

    [JsonPropertyName("owned_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? OwnedById { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }
}
