using Devlane.Domain.Common;

namespace Devlane.Domain.Issues;

public sealed class IssueLink
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public Guid IssueId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển liên kết issue thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["title"] = Title,
            ["url"] = Url,
            ["issue_id"] = IssueId,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["created_at"] = IssueJson.U(CreatedAt),
            ["updated_at"] = IssueJson.U(UpdatedAt),
        };
        IssueJson.Put(d, "created_by_id", CreatedById);
        IssueJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
