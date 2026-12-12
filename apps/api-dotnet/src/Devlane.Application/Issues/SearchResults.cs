using System.Text.Json.Serialization;

namespace Devlane.Application.Issues;

public sealed class SearchResults
{
    [JsonPropertyName("issue")]
    public List<SearchHit> Issue { get; } = [];
    [JsonPropertyName("epic")]
    public List<SearchHit> Epic { get; } = [];
    [JsonPropertyName("cycle")]
    public List<SearchHit> Cycle { get; } = [];
    [JsonPropertyName("module")]
    public List<SearchHit> Module { get; } = [];
    [JsonPropertyName("view")]
    public List<SearchHit> View { get; } = [];
    [JsonPropertyName("page")]
    public List<SearchHit> Page { get; } = [];
    [JsonPropertyName("project")]
    public List<SearchHit> Project { get; } = [];
}
