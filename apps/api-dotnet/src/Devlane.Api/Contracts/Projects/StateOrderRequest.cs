using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Projects;

/// <summary>Vị trí mới của một trạng thái.</summary>
public sealed class StateOrderRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Id { get; init; }
    [JsonConverter(typeof(LenientConverter<double?>))]
    public double? Sequence { get; init; }
}
