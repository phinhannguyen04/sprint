using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Projects;

/// <summary>Body sắp xếp lại trạng thái.</summary>
public sealed class ReorderStatesRequest
{
    [JsonConverter(typeof(LenientListConverter<StateOrderRequest>))]
    public List<StateOrderRequest?>? States { get; init; }
}
