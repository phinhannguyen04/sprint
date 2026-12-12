namespace Devlane.Domain.EpicsEstimates;

// ===================== Intake =====================
public sealed class IntakeRow
{
    public Guid Id { get; set; }
    public Guid IntakeId { get; set; }
    public Guid IssueId { get; set; }
    public int Status { get; set; }
    public DateTime? SnoozedTill { get; set; }
    public Guid? DuplicateToId { get; set; }
    public string? Source { get; set; }
    public string? SourceEmail { get; set; }
    public string? ExternalSource { get; set; }
    public string? ExternalId { get; set; }
    public string? Extra { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
