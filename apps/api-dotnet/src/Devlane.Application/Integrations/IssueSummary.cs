using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations;

public sealed class IssueSummary
{
    [JsonPropertyName("issue_id")]
    public Guid IssueId { get; set; }
    [JsonPropertyName("total")]
    public int Total { get; set; }
    [JsonPropertyName("open")]
    public int Open { get; set; }
    [JsonPropertyName("merged")]
    public int Merged { get; set; }
    [JsonPropertyName("closed")]
    public int Closed { get; set; }
    [JsonPropertyName("draft")]
    public int Draft { get; set; }
    [JsonPropertyName("latest_state")]
    public string LatestState { get; set; } = "";
}
