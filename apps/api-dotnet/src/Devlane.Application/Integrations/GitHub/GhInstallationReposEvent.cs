using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhInstallationReposEvent
{
    [JsonPropertyName("installation")] public GhInstallation Installation { get; set; } = new();
    [JsonPropertyName("repositories_added")] public List<GhRepoLite>? Added { get; set; }
    [JsonPropertyName("repositories_removed")] public List<GhRepoLite>? Removed { get; set; }
}
