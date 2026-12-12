using System.Text.Json.Serialization;

namespace Devlane.Application.Messaging;

public sealed class SendEmailPayload
{
    [JsonPropertyName("to")] public string To { get; set; } = "";
    [JsonPropertyName("subject")] public string Subject { get; set; } = "";
    [JsonPropertyName("body")] public string Body { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("invite_url"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? InviteUrl { get; set; }
    [JsonPropertyName("extra"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, string>? Extra { get; set; }
}
