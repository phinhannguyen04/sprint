namespace Devlane.Domain.Issues;

public sealed class IssueComment
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string? CommentText { get; set; }
    public string Access { get; set; } = "INTERNAL";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
