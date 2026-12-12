using Devlane.Domain.Common;

namespace Devlane.Domain.Issues;

/// <summary>Port of model.Issue (+ the derived id lists the service fills in).</summary>
public sealed class Issue
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? DescriptionHtml { get; set; }
    public string? Priority { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public int SequenceId { get; set; } = 1;
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? StateId { get; set; }
    public Guid? ParentId { get; set; }
    public List<Guid>? AssigneeIds { get; set; }
    public List<Guid>? LabelIds { get; set; }
    public List<Guid>? CycleIds { get; set; }
    public List<Guid>? ModuleIds { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime? ArchivedAt { get; set; }
    public bool IsDraft { get; set; }
    public bool IsEpic { get; set; }
    public string? Type { get; set; } = "task";
    public Guid? EstimatePointId { get; set; }

    /// <summary>Chuyển issue thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        IssueJson.Put(d, "description_html", DescriptionHtml);
        IssueJson.Put(d, "priority", Priority);
        if (StartDate is not null)
        {
            d["start_date"] = IssueJson.U(StartDate.Value.Date);
        }
        if (TargetDate is not null)
        {
            d["target_date"] = IssueJson.U(TargetDate.Value.Date);
        }
        d["sequence_id"] = SequenceId;
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        IssueJson.Put(d, "state_id", StateId);
        IssueJson.Put(d, "parent_id", ParentId);
        if (AssigneeIds is { Count: > 0 })
        {
            d["assignee_ids"] = AssigneeIds;
        }
        if (LabelIds is { Count: > 0 })
        {
            d["label_ids"] = LabelIds;
        }
        if (CycleIds is { Count: > 0 })
        {
            d["cycle_ids"] = CycleIds;
        }
        if (ModuleIds is { Count: > 0 })
        {
            d["module_ids"] = ModuleIds;
        }
        d["created_at"] = IssueJson.U(CreatedAt);
        d["updated_at"] = IssueJson.U(UpdatedAt);
        IssueJson.Put(d, "created_by_id", CreatedById);
        IssueJson.Put(d, "updated_by_id", UpdatedById);
        d["sort_order"] = SortOrder;
        IssueJson.PutTime(d, "archived_at", ArchivedAt);
        d["is_draft"] = IsDraft;
        d["is_epic"] = IsEpic;
        IssueJson.Put(d, "type", Type);
        IssueJson.Put(d, "estimate_point_id", EstimatePointId);
        return d;
    }
}
