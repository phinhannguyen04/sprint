using System.Text.Json.Serialization;

namespace Devlane.Application.Caching;

public sealed class MagicCodeLoginData
{
    [JsonPropertyName("m")] public string CodeMac { get; set; } = "";
    [JsonPropertyName("a")] public int Attempts { get; set; }
    [JsonPropertyName("it"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? InviteToken { get; set; }
    [JsonPropertyName("su")] public bool IsSignup { get; set; }
}
