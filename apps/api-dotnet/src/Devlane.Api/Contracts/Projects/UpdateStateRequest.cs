using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Projects;

/// <summary>Body cập nhật trạng thái.</summary>
public sealed class UpdateStateRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Name { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Color { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Group { get; init; }
    [JsonConverter(typeof(LenientConverter<double?>))]
    public double? Sequence { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? Default { get; init; }
}
