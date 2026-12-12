using System.Text.Json;

namespace Devlane.Api.Contracts.Integrations;

/// <summary>Body xuất dữ liệu.</summary>
public sealed class CreateExportRequest
{
    public string? Name { get; init; }
    public JsonElement ProjectIds { get; init; }
}
