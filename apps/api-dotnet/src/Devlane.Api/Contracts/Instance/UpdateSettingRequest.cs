using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Instance;

/// <summary>Body cập nhật một nhóm cài đặt.</summary>
public sealed class UpdateSettingRequest
{
    [JsonConverter(typeof(LenientConverter<JsonObject>))]
    public JsonObject? Value { get; init; }
}
