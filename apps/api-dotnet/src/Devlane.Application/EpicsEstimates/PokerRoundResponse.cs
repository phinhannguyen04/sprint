using System.Text.Json.Serialization;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Dữ liệu trả về của vòng planning poker.</summary>
public sealed record PokerRoundResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("project_id")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("issue_id")]
    public Guid IssueId { get; init; }

    [JsonPropertyName("status")]
    public string Status { get; init; } = null!;

    [JsonPropertyName("started_by_id")]
    public Guid StartedById { get; init; }

    [JsonPropertyName("final_value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FinalValue { get; init; }

    [JsonPropertyName("final_estimate_point_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? FinalEstimatePointId { get; init; }

    [JsonPropertyName("revealed_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? RevealedAt { get; init; }

    [JsonPropertyName("finalized_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? FinalizedAt { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }
}
