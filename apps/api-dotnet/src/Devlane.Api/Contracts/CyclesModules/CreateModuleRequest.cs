namespace Devlane.Api.Contracts.CyclesModules;

/// <summary>Body tạo module.</summary>
public sealed class CreateModuleRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Status { get; init; }
    public string? StartDate { get; init; }
    public string? TargetDate { get; init; }
    public string? LeadId { get; init; }
    public List<string?>? MemberIds { get; init; }
}
