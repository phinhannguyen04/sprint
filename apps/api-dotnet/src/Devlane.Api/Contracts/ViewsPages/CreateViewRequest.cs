using System.Text.Json.Nodes;

namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body tạo view.</summary>
public sealed class CreateViewRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? ProjectId { get; init; }
    public JsonObject? Query { get; init; }
    public JsonObject? Filters { get; init; }
    public JsonObject? DisplayFilters { get; init; }
    public JsonObject? DisplayProperties { get; init; }
}
