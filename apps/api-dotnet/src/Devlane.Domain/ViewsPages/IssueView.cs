namespace Devlane.Domain.ViewsPages;

public sealed class IssueView
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Query { get; set; }
    public string? Filters { get; set; }
    public string? DisplayFilters { get; set; }
    public string? DisplayProperties { get; set; }
    public string? RichFilters { get; set; }
    public short AccessLevel { get; set; } = 1;
    public double SortOrder { get; set; } = 65535;
    public string? LogoProps { get; set; }
    public Guid OwnedById { get; set; }
    public bool IsLocked { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public bool IsFavorite { get; set; }
}
