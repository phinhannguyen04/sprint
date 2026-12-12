namespace Devlane.Domain.Issues;

public sealed class IssueActivity
{
    public Guid Id { get; set; }
    public Guid? IssueId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Verb { get; set; } = "created";
    public string? Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? CommentText { get; set; }
    public Guid? IssueCommentId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public Guid? ActorId { get; set; }
    public Guid? OldIdentifier { get; set; }
    public Guid? NewIdentifier { get; set; }
    public double? Epoch { get; set; }
}
