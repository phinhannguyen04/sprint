namespace Devlane.Domain.Projects;

public sealed class UserFavorite
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid EntityIdentifier { get; set; }
    public bool IsFolder { get; set; }
    public Guid? ParentId { get; set; }
    public double SortOrder { get; set; } = 65535;
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
