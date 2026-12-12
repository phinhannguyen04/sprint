using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhInstallation
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("account")] public GhAccount Account { get; set; } = new();
}
