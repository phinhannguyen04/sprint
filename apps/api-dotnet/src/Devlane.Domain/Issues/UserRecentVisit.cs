using Devlane.Domain.Common;

namespace Devlane.Domain.Issues;

public sealed class UserRecentVisit
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid UserId { get; set; }
    public Guid? EntityIdentifier { get; set; }
    public string EntityName { get; set; } = "";
    public DateTime LastVisitedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển lượt truy cập thành object JSON kèm tên và mã hiển thị.</summary>
    public Dictionary<string, object?> ToJson(string? displayTitle = null, string? displayIdentifier = null)
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["workspace_id"] = WorkspaceId };
        IssueJson.Put(d, "project_id", ProjectId);
        d["user_id"] = UserId;
        IssueJson.Put(d, "entity_identifier", EntityIdentifier);
        d["entity_name"] = EntityName;
        d["last_visited_at"] = IssueJson.U(LastVisitedAt);
        d["created_at"] = IssueJson.U(CreatedAt);
        d["updated_at"] = IssueJson.U(UpdatedAt);
        IssueJson.Put(d, "created_by_id", CreatedById);
        IssueJson.Put(d, "updated_by_id", UpdatedById);
        IssueJson.Put(d, "display_title", displayTitle);
        IssueJson.Put(d, "display_identifier", displayIdentifier);
        return d;
    }
}
