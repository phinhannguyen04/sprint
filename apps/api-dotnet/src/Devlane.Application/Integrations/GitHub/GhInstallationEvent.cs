using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhInstallationEvent
{
    [JsonPropertyName("action")] public string Action { get; set; } = "";
    [JsonPropertyName("installation")] public GhInstallation Installation { get; set; } = new();
}
