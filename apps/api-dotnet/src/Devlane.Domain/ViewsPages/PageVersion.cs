namespace Devlane.Domain.ViewsPages;

public sealed class PageVersion
{
    public Guid Id { get; set; }
    public Guid PageId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid OwnedById { get; set; }
    public DateTime LastSavedAt { get; set; }
    public string? DescriptionHtml { get; set; }
    public string? DescriptionStripped { get; set; }
    public string? DescriptionJson { get; set; }
    public string? SubPagesData { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
