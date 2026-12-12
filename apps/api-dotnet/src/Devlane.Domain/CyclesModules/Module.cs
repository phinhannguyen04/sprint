using Devlane.Domain.Common;

namespace Devlane.Domain.CyclesModules;

/// <summary>Port of model.Module (member_ids and issue_count are filled by the service).</summary>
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

    /// <summary>Chuyển module thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        ProjectJson.Put(d, "description", Description);
        if (StartDate is { } s)
        {
            d["start_date"] = ProjectJson.U(s);
        }
        if (TargetDate is { } t)
        {
            d["target_date"] = ProjectJson.U(t);
        }
        d["status"] = Status ?? "";
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        if (IssueCount != 0)
        {
            d["issue_count"] = IssueCount;
        }
        ProjectJson.Put(d, "lead_id", LeadId);
        d["member_ids"] = MemberIds;
        d["sort_order"] = SortOrder;
        d["created_at"] = ProjectJson.U(CreatedAt);
        d["updated_at"] = ProjectJson.U(UpdatedAt);
        ProjectJson.Put(d, "created_by_id", CreatedById);
        ProjectJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
