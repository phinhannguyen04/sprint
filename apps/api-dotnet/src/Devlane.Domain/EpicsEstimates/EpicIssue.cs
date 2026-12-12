namespace Devlane.Domain.EpicsEstimates;

// ===================== Epics (issues with is_epic = 1) =====================
public sealed class EpicIssue
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Priority { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public int SequenceId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? StateId { get; set; }
    public Guid? ParentId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public double SortOrder { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public bool IsDraft { get; set; }
    public bool IsEpic { get; set; }
    public string? DescriptionHtml { get; set; }
    public string? Type { get; set; }
    public Guid? EstimatePointId { get; set; }
    public List<Guid> AssigneeIds { get; set; } = [];
    public List<Guid> LabelIds { get; set; } = [];
}
