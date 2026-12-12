using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhPullRequest
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("state")] public string State { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("body")] public string? Body { get; set; }
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("merged")] public bool Merged { get; set; }
    [JsonPropertyName("merged_at")] public DateTime? MergedAt { get; set; }
    [JsonPropertyName("closed_at")] public DateTime? ClosedAt { get; set; }
    [JsonPropertyName("user")] public GhAccount User { get; set; } = new();
    [JsonPropertyName("head")] public GhBranch Head { get; set; } = new();
    [JsonPropertyName("base")] public GhBranch Base { get; set; } = new();

    /// <summary>Suy ra trạng thái hiệu lực của pull request: merged, closed hoặc open.</summary>
    public string EffectiveState() => Merged ? "merged" : State == "closed" ? "closed" : "open";
}
