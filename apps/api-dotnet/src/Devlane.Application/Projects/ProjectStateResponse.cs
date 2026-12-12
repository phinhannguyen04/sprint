using System.Text.Json.Serialization;

namespace Devlane.Application.Projects;

/// <summary>Dữ liệu trả về của state.</summary>
public sealed record ProjectStateResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = null!;

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    [JsonPropertyName("color")]
    public string Color { get; init; } = null!;

    [JsonPropertyName("slug")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Slug { get; init; }

    [JsonPropertyName("project_id")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }

    [JsonPropertyName("sequence")]
    public double Sequence { get; init; }

    [JsonPropertyName("group")]
    public string Group { get; init; } = null!;

    [JsonPropertyName("default")]
    public bool Default { get; init; }
}
