using System.Text.Json.Serialization;
using Devlane.Application.Common;

namespace Devlane.Application.Issues;

public sealed class SearchHit
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";
    [JsonPropertyName("project_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ProjectId { get; set; }
    [JsonPropertyName("project_identifier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProjectIdentifier { get; set => field = ResponseValues.Text(value); }
    [JsonPropertyName("sequence_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SequenceId { get; set; }
}
