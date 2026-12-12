using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhIssueComment
{
    [JsonPropertyName("body")] public string Body { get; set; } = "";
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("user")] public GhAccount User { get; set; } = new();
}
