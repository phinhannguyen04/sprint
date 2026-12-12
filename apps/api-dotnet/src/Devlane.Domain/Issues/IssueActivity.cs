using Devlane.Domain.Common;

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

    /// <summary>Chuyển hoạt động thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id };
        IssueJson.Put(d, "issue_id", IssueId);
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["verb"] = Verb;
        if (Field is not null)
        {
            d["field"] = Field;
        }
        if (OldValue is not null)
        {
            d["old_value"] = OldValue;
        }
        if (NewValue is not null)
        {
            d["new_value"] = NewValue;
        }
        if (CommentText is not null)
        {
            d["comment"] = CommentText;
        }
        IssueJson.Put(d, "issue_comment_id", IssueCommentId);
        d["created_at"] = IssueJson.U(CreatedAt);
        d["updated_at"] = IssueJson.U(UpdatedAt);
        IssueJson.Put(d, "created_by_id", CreatedById);
        IssueJson.Put(d, "updated_by_id", UpdatedById);
        IssueJson.Put(d, "actor_id", ActorId);
        IssueJson.Put(d, "old_identifier", OldIdentifier);
        IssueJson.Put(d, "new_identifier", NewIdentifier);
        if (Epoch is not null)
        {
            d["epoch"] = Epoch;
        }
        return d;
    }
}
