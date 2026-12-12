using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhPushEvent
{
    [JsonPropertyName("ref")] public string Ref { get; set; } = "";
    [JsonPropertyName("created")] public bool Created { get; set; }
    [JsonPropertyName("deleted")] public bool Deleted { get; set; }
    [JsonPropertyName("commits")] public List<GhPushCommit> Commits { get; set; } = [];
    [JsonPropertyName("repository")] public GhRepoLite Repository { get; set; } = new();
    [JsonPropertyName("installation")] public GhInstallation? Installation { get; set; }
    [JsonPropertyName("sender")] public GhAccount Sender { get; set; } = new();
}
