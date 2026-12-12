using System.Text.Json.Nodes;
using Devlane.Domain.Common;

namespace Devlane.Domain.Projects;

/// <summary>Port of model.Project. Soft-deleted rows are never loaded (deleted_at IS NULL filter in the store).</summary>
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

    /// <summary>Chuyển project thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["workspace_id"] = WorkspaceId, ["name"] = Name };
        ProjectJson.Put(d, "description", Description);
        ProjectJson.Put(d, "identifier", Identifier);
        ProjectJson.Put(d, "slug", Slug);
        d["network"] = Network;
        d["created_at"] = ProjectJson.U(CreatedAt);
        d["updated_at"] = ProjectJson.U(UpdatedAt);
        ProjectJson.Put(d, "created_by_id", CreatedById);
        ProjectJson.Put(d, "default_assignee_id", DefaultAssigneeId);
        ProjectJson.Put(d, "project_lead_id", ProjectLeadId);
        ProjectJson.Put(d, "updated_by_id", UpdatedById);
        ProjectJson.Put(d, "default_state_id", DefaultStateId);
        ProjectJson.Put(d, "emoji", Emoji);
        if (!string.IsNullOrWhiteSpace(IconProp) && JsonNode.Parse(IconProp) is JsonObject o && o.Count > 0)
        {
            d["icon_prop"] = o;
        }
        d["module_view"] = ModuleView;
        d["cycle_view"] = CycleView;
        d["issue_views_view"] = IssueViewsView;
        d["page_view"] = PageView;
        d["intake_view"] = IntakeView;
        d["is_time_tracking_enabled"] = IsTimeTrackingEnabled;
        d["guest_view_all_features"] = GuestViewAllFeatures;
        ProjectJson.Put(d, "cover_image", CoverImage);
        d["timezone"] = Timezone;
        d["archive_in"] = ArchiveIn;
        d["close_in"] = CloseIn;
        if (ArchivedAt is not null)
        {
            d["archived_at"] = ProjectJson.U(ArchivedAt.Value);
        }
        return d;
    }
}
