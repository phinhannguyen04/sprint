namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Body tạo epic.</summary>
public sealed class CreateEpicRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Priority { get; init; }
    public Guid? StateId { get; init; }
    public List<Guid>? AssigneeIds { get; init; }
    public List<Guid>? LabelIds { get; init; }
}
