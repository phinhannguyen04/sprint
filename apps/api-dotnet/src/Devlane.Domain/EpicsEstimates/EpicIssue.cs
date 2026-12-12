using System.Text.Json.Nodes;
using Devlane.Domain.Common;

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

    /// <summary>JSON shape of Go's model.Issue (omitempty fields dropped when empty).</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        if (!string.IsNullOrWhiteSpace(Description))
        {
            try
            {
                var n = JsonNode.Parse(Description);
                if (n is JsonObject o && o.Count > 0)
                {
                    d["description"] = n;
                }

            }
            catch (Exception) { /* ignore */ }
        }
        EpicJson.Put(d, "description_html", DescriptionHtml);
        EpicJson.Put(d, "priority", Priority);
        EpicJson.Put(d, "start_date", StartDate);
        EpicJson.Put(d, "target_date", TargetDate);
        d["sequence_id"] = SequenceId;
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        EpicJson.Put(d, "state_id", StateId);
        EpicJson.Put(d, "parent_id", ParentId);
        if (AssigneeIds.Count > 0)
        {
            d["assignee_ids"] = AssigneeIds;
        }
        if (LabelIds.Count > 0)
        {
            d["label_ids"] = LabelIds;
        }
        d["created_at"] = EpicJson.U(CreatedAt);
        d["updated_at"] = EpicJson.U(UpdatedAt);
        EpicJson.Put(d, "created_by_id", CreatedById);
        EpicJson.Put(d, "updated_by_id", UpdatedById);
        d["sort_order"] = SortOrder;
        EpicJson.Put(d, "archived_at", ArchivedAt);
        d["is_draft"] = IsDraft;
        d["is_epic"] = IsEpic;
        EpicJson.Put(d, "type", Type);
        EpicJson.Put(d, "estimate_point_id", EstimatePointId);
        return d;
    }
}
