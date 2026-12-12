namespace Devlane.Domain.Projects;

/// <summary>Project. Store không tải dòng đã xoá mềm (deleted_at IS NULL).</summary>
public sealed class Project
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Identifier { get; set; }
    public string? Slug { get; set; }
    public short Network { get; set; } = ProjectNetwork.Public;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? DefaultAssigneeId { get; set; }
    public Guid? ProjectLeadId { get; set; }
    public Guid? UpdatedById { get; set; }
    public Guid? DefaultStateId { get; set; }
    public string? Emoji { get; set; }
    /// <summary>Raw JSON text of icon_prop ("{}" when empty).</summary>
    public string? IconProp { get; set; }
    public bool ModuleView { get; set; } = true;
    public bool CycleView { get; set; } = true;
    public bool IssueViewsView { get; set; } = true;
    public bool PageView { get; set; } = true;
    public bool IntakeView { get; set; } = true;
    public bool IsTimeTrackingEnabled { get; set; }
    public bool GuestViewAllFeatures { get; set; }
    public string? CoverImage { get; set; }
    public string Timezone { get; set; } = "UTC";
    public int ArchiveIn { get; set; }
    public int CloseIn { get; set; }
    public DateTime? ArchivedAt { get; set; }
}
