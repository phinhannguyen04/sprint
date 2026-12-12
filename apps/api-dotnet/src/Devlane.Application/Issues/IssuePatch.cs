namespace Devlane.Application.Issues;

public sealed class IssuePatch
{
    public string? Name, Priority, Description, Type;
    public Guid? StateId, ParentId;
    public List<Guid>? AssigneeIds, LabelIds;
    public bool StartDateSet, TargetDateSet;
    public DateTime? StartDate, TargetDate;
    public bool? IsDraft;
    public bool EstimateSet;
    public Guid? EstimatePointId;
    public double? SortOrder;
}
