using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Devlane.Application.ViewsPages;

/// <summary>Dữ liệu trả về của phiên bản trang.</summary>
public sealed record PageVersionResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("page_id")]
    public Guid PageId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("owned_by_id")]
    public Guid OwnedById { get; init; }

    [JsonPropertyName("last_saved_at")]
    public DateTime LastSavedAt { get; init; }

    [JsonPropertyName("description_html")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DescriptionHtml { get; init; }

    [JsonPropertyName("description_stripped")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DescriptionStripped { get; init; }

    [JsonPropertyName("description_json")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? DescriptionJson { get; init; }

    [JsonPropertyName("sub_pages_data")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? SubPagesData { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }
}
