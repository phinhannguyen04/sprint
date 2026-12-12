using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhBranch
{
    [JsonPropertyName("ref")] public string Ref { get; set; } = "";
    [JsonPropertyName("sha")] public string Sha { get; set; } = "";
}
