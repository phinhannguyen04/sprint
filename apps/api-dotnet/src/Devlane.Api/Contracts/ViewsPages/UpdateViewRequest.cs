using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body cập nhật view.</summary>
public sealed class UpdateViewRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Name { get; init; }
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Description { get; init; }
    [JsonConverter(typeof(LenientConverter<JsonObject>))]
    public JsonObject? Query { get; init; }
    [JsonConverter(typeof(LenientConverter<JsonObject>))]
    public JsonObject? Filters { get; init; }
    [JsonConverter(typeof(LenientConverter<JsonObject>))]
    public JsonObject? DisplayFilters { get; init; }
    [JsonConverter(typeof(LenientConverter<JsonObject>))]
    public JsonObject? DisplayProperties { get; init; }
}
