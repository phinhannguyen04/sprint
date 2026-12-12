namespace Devlane.Domain.CyclesModules;

/// <summary>Module; member_ids và issue_count do service điền.</summary>
public sealed class Module
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public string? Status { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public int IssueCount { get; set; }
    public Guid? LeadId { get; set; }
    public List<Guid> MemberIds { get; set; } = [];
    public double SortOrder { get; set; } = 65535;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
