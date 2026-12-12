namespace Devlane.Domain.Issues;

public sealed class IssueAttachment
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public Guid AssetId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
}
