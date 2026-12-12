using System.Text.Json;
using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations.GitHub;

public sealed class GhIssueLite
{
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("pull_request")] public JsonElement? PullRequest { get; set; }
    public bool IsPullRequest => PullRequest is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined };
}
