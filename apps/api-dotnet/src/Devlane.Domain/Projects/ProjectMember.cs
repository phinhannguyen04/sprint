using Devlane.Domain.Common;

namespace Devlane.Domain.Projects;

public sealed class ProjectMember
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? MemberId { get; set; }
    public short Role { get; set; } = 10;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Chuyển thành viên project thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson() => new()
    {
        ["id"] = Id,
        ["project_id"] = ProjectId,
        ["workspace_id"] = WorkspaceId,
        ["member_id"] = MemberId,
        ["role"] = Role,
        ["created_at"] = ProjectJson.U(CreatedAt),
        ["updated_at"] = ProjectJson.U(UpdatedAt),
    };
}
