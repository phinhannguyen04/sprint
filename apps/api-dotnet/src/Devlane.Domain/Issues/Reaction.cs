using Devlane.Domain.Common;

namespace Devlane.Domain.Issues;

/// <summary>issue_reactions / comment_reactions row. <see cref="TargetId"/> is issue_id or comment_id.</summary>
public sealed class Reaction
{
    public Guid Id { get; set; }
    public Guid TargetId { get; set; }
    public string ReactionName { get; set; } = "";
    public Guid ActorId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Chuyển cảm xúc thành object JSON, id đối tượng đặt dưới khoá chỉ định.</summary>
    public Dictionary<string, object?> ToJson(string targetKey) => new()
    {
        ["id"] = Id,
        [targetKey] = TargetId,
        ["reaction"] = ReactionName,
        ["actor_id"] = ActorId,
        ["project_id"] = ProjectId,
        ["workspace_id"] = WorkspaceId,
        ["created_at"] = IssueJson.U(CreatedAt),
    };
}
