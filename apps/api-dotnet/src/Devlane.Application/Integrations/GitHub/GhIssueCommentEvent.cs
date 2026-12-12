using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhIssueCommentEvent
{
    [JsonPropertyName("issue")] public GhIssueLite Issue { get; set; } = new();
    [JsonPropertyName("comment")] public GhIssueComment Comment { get; set; } = new();
    [JsonPropertyName("repository")] public GhRepoLite Repository { get; set; } = new();
    [JsonPropertyName("installation")] public GhInstallation? Installation { get; set; }
}
