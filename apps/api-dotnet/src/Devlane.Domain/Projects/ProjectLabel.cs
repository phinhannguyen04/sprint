namespace Devlane.Domain.Projects;

public sealed class ProjectLabel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ParentId { get; set; }
    public string? Color { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
