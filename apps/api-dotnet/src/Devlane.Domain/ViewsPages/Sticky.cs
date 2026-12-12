namespace Devlane.Domain.ViewsPages;

public sealed class Sticky
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#0d0d0d";
    public string? Description { get; set; }
    public double SortOrder { get; set; } = 65535;
    public Guid WorkspaceId { get; set; }
    public Guid OwnerId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
