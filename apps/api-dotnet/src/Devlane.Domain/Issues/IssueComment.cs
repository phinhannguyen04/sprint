using Devlane.Domain.Common;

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

    /// <summary>Chuyển bình luận thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["issue_id"] = IssueId,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["comment"] = CommentText ?? "",
            ["access"] = Access,
            ["created_at"] = IssueJson.U(CreatedAt),
            ["updated_at"] = IssueJson.U(UpdatedAt),
        };
        IssueJson.Put(d, "created_by_id", CreatedById);
        IssueJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
