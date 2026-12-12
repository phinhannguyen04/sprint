using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Projects;

/// <summary>Body cập nhật nhãn.</summary>
public sealed class UpdateLabelRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Name { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Color { get; init; }
}
