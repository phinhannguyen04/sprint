using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.CyclesModules;

/// <summary>Body cập nhật liên kết module.</summary>
public sealed class UpdateModuleLinkRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Title { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Url { get; init; }
}
