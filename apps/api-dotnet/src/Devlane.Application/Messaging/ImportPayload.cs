using System.Text.Json.Serialization;

namespace Devlane.Application.Messaging;

public sealed class ImportPayload
{
    [JsonPropertyName("importer_id")] public string ImporterId { get; set; } = "";
}
