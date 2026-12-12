using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhPushCommit
{
    [JsonPropertyName("message")] public string Message { get; set; } = "";
}
