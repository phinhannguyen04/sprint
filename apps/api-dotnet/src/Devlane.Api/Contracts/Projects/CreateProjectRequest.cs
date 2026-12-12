using System.Text.Json.Nodes;

namespace Devlane.Api.Contracts.Projects;

/// <summary>Body tạo project.</summary>
public class CreateProjectRequest
{
    public string? Name { get; init; }
    public string? Identifier { get; init; }
    public string? Description { get; init; }
    public string? Timezone { get; init; }
    public string? CoverImage { get; init; }
    public string? Emoji { get; init; }
    public bool? GuestViewAllFeatures { get; init; }
    public short? Network { get; init; }
    public bool? ModuleView { get; init; }
    public bool? CycleView { get; init; }
    public bool? IssueViewsView { get; init; }
    public bool? PageView { get; init; }
    public bool? IntakeView { get; init; }
    public bool? IsTimeTrackingEnabled { get; init; }
    public JsonObject? IconProp { get; init; }
    public string? ProjectLeadId { get; init; }
    public string? DefaultAssigneeId { get; init; }
}
