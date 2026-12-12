namespace Devlane.Domain.Workspaces;

public sealed class Workspace
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Logo { get; set; }
    public string Slug { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid OwnerId { get; set; }
    public Guid? UpdatedById { get; set; }
    public string? OrganizationSize { get; set; }
    public string Timezone { get; set; } = "UTC";
    public string? BackgroundColor { get; set; }
}
