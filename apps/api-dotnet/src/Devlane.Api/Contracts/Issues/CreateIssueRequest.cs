namespace Devlane.Api.Contracts.Issues;

/// <summary>Body tạo issue.</summary>
public sealed class CreateIssueRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Priority { get; init; }
    public Guid? StateId { get; init; }
    public Guid? ParentId { get; init; }
    public string? StartDate { get; init; }
    public string? TargetDate { get; init; }
    public List<Guid>? AssigneeIds { get; init; }
    public List<Guid>? LabelIds { get; init; }
    public bool? IsDraft { get; init; }
}
