namespace Devlane.Api.Contracts.CyclesModules;

/// <summary>Body tạo cycle.</summary>
public sealed class CreateCycleRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? StartDate { get; init; }
    public string? EndDate { get; init; }
}
