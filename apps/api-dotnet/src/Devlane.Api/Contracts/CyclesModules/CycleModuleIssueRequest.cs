namespace Devlane.Api.Contracts.CyclesModules;

/// <summary>Body thêm issue vào cycle hoặc module.</summary>
public sealed class CycleModuleIssueRequest
{
    public string? IssueId { get; init; }
}
