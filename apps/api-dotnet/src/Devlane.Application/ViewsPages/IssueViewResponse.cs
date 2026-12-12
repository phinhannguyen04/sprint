using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Devlane.Application.ViewsPages;

/// <summary>Dữ liệu trả về của view.</summary>
public sealed record IssueViewResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = null!;

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    [JsonPropertyName("query")]
    public JsonObject Query { get; init; } = null!;

    [JsonPropertyName("filters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? Filters { get; init; }

    [JsonPropertyName("display_filters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? DisplayFilters { get; init; }

    [JsonPropertyName("display_properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? DisplayProperties { get; init; }

    [JsonPropertyName("rich_filters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? RichFilters { get; init; }

    [JsonPropertyName("access")]
    public short Access { get; init; }

    [JsonPropertyName("sort_order")]
    public double SortOrder { get; init; }

    [JsonPropertyName("logo_props")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? LogoProps { get; init; }

    [JsonPropertyName("owned_by_id")]
    public Guid OwnedById { get; init; }

    [JsonPropertyName("is_locked")]
    public bool IsLocked { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("project_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ProjectId { get; init; }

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

    [JsonPropertyName("is_favorite")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsFavorite { get; init; }
}
