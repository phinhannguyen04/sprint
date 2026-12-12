using System.Text.Json.Nodes;

namespace Devlane.Application.Projects;

public sealed class ProjectPatch
{
    public string? Name, Identifier, Description, Timezone, CoverImage, Emoji;
    public JsonObject? IconProp;
    public bool LeadSet; public Guid? Lead;
    public bool AssigneeSet; public Guid? Assignee;
    public bool? GuestViewAllFeatures, ModuleView, CycleView, IssueViewsView, PageView, IntakeView, IsTimeTrackingEnabled;
    public short? Network;
    public int? ArchiveIn, CloseIn;
}
