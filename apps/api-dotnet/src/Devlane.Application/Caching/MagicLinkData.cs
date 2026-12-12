using System.Text.Json.Serialization;

namespace Devlane.Application.Caching;

public sealed class MagicLinkData
{
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("token")] public string Token { get; set; } = "";
    [JsonPropertyName("current_attempt")] public int CurrentAttempt { get; set; }
}
