using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhPullRequestEvent
{
    [JsonPropertyName("action")] public string Action { get; set; } = "";
    [JsonPropertyName("pull_request")] public GhPullRequest PullRequest { get; set; } = new();
    [JsonPropertyName("repository")] public GhRepoLite Repository { get; set; } = new();
    [JsonPropertyName("installation")] public GhInstallation? Installation { get; set; }
}
