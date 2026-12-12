namespace Devlane.Domain.ViewsPages;

public sealed class WorkspaceUserLink
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string Url { get; set; } = "";
    public string? Metadata { get; set; }
    public Guid OwnerId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
