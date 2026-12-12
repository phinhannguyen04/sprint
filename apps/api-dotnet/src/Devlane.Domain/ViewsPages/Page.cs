namespace Devlane.Domain.ViewsPages;

public sealed class Page
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? DescriptionHtml { get; set; }
    public Guid OwnedById { get; set; }
    public Guid WorkspaceId { get; set; }
    public short AccessLevel { get; set; }
    public string? Color { get; set; }
    public Guid? ParentId { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public bool IsLocked { get; set; }
    public string? ViewProps { get; set; }
    public string? LogoProps { get; set; }
    public bool IsGlobal { get; set; }
    public Guid? MovedToPage { get; set; }
    public Guid? MovedToProject { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
