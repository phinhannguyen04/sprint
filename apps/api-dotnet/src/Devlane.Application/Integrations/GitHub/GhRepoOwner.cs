using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhRepoOwner
{
    [JsonPropertyName("login")] public string Login { get; set; } = "";
    [JsonPropertyName("id")] public long Id { get; set; }
}
