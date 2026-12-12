using System.Text.Json;

namespace Devlane.Api.Contracts.CyclesModules;

/// <summary>Body cập nhật module.</summary>
public sealed class UpdateModuleRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Status { get; init; }
    public JsonElement StartDate { get; init; }
    public JsonElement TargetDate { get; init; }
    public string? LeadId { get; init; }
    public List<string?>? MemberIds { get; init; }
}
