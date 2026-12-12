using System.Text.Json.Serialization;

namespace Devlane.Application.Analytics;

public sealed class AnalyticsResult
{
    [JsonPropertyName("by_state")]
    public Dictionary<string, long> ByState { get; } = new();
    [JsonPropertyName("by_priority")]
    public Dictionary<string, long> ByPriority { get; } = new();
    [JsonPropertyName("by_assignee")]
    public Dictionary<string, long> ByAssignee { get; } = new();
    [JsonPropertyName("by_label")]
    public Dictionary<string, long> ByLabel { get; } = new();
    [JsonPropertyName("trend")]
    public List<object> Trend { get; } = new();
}
