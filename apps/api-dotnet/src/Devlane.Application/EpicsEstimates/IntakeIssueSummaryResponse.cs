using System.Text.Json.Serialization;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Thông tin tóm tắt của work item đính kèm một mục intake.</summary>
public sealed record IntakeIssueSummaryResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = null!;

    [JsonPropertyName("sequence_id")]
    public int SequenceId { get; init; }

    [JsonPropertyName("priority")]
    public string Priority { get; init; } = null!;

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }
}
