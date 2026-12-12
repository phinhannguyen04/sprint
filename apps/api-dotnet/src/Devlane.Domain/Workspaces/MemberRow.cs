using Devlane.Domain.Common;

namespace Devlane.Domain.Workspaces;

public sealed class MemberRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid MemberId { get; set; }
    public short Role { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Chuyển thành viên workspace thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson() => new()
    {
        ["id"] = Id,
        ["workspace_id"] = WorkspaceId,
        ["member_id"] = MemberId,
        ["role"] = Role,
        ["created_at"] = ExtrasJson.Utc(CreatedAt),
        ["updated_at"] = ExtrasJson.Utc(UpdatedAt),
    };
}
