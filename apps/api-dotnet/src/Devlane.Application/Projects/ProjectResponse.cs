using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Devlane.Application.Projects;

/// <summary>Dữ liệu trả về của project.</summary>
public sealed record ProjectResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = null!;

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    [JsonPropertyName("identifier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Identifier { get; init; }

    [JsonPropertyName("slug")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Slug { get; init; }

    [JsonPropertyName("network")]
    public short Network { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }

    [JsonPropertyName("created_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CreatedById { get; init; }

    [JsonPropertyName("default_assignee_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? DefaultAssigneeId { get; init; }

    [JsonPropertyName("project_lead_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ProjectLeadId { get; init; }

    [JsonPropertyName("updated_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? UpdatedById { get; init; }

    [JsonPropertyName("default_state_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? DefaultStateId { get; init; }

    [JsonPropertyName("emoji")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Emoji { get; init; }

    [JsonPropertyName("icon_prop")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? IconProp { get; init; }

    [JsonPropertyName("module_view")]
    public bool ModuleView { get; init; }

    [JsonPropertyName("cycle_view")]
    public bool CycleView { get; init; }

    [JsonPropertyName("issue_views_view")]
    public bool IssueViewsView { get; init; }

    [JsonPropertyName("page_view")]
    public bool PageView { get; init; }

    [JsonPropertyName("intake_view")]
    public bool IntakeView { get; init; }

    [JsonPropertyName("is_time_tracking_enabled")]
    public bool IsTimeTrackingEnabled { get; init; }

    [JsonPropertyName("guest_view_all_features")]
    public bool GuestViewAllFeatures { get; init; }

    [JsonPropertyName("cover_image")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CoverImage { get; init; }

    [JsonPropertyName("timezone")]
    public string Timezone { get; init; } = null!;

    [JsonPropertyName("archive_in")]
    public int ArchiveIn { get; init; }

    [JsonPropertyName("close_in")]
    public int CloseIn { get; init; }

    [JsonPropertyName("archived_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? ArchivedAt { get; init; }
}
