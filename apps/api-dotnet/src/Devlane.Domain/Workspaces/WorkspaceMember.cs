namespace Devlane.Domain.Workspaces;

public sealed class WorkspaceMember
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid MemberId { get; set; }
    public short Role { get; set; }
    public string? MemberDisplayName { get; set; }
    public string? MemberEmail { get; set; }
    public string? MemberAvatar { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Chuyển thành viên workspace kèm thông tin người dùng thành object JSON.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["workspace_id"] = WorkspaceId,
            ["member_id"] = MemberId,
            ["role"] = Role,
            ["created_at"] = CreatedAt,
            ["updated_at"] = UpdatedAt,
        };
        if (!string.IsNullOrEmpty(MemberDisplayName))
        {
            d["member_display_name"] = MemberDisplayName;
        }
        if (MemberEmail is not null)
        {
            d["member_email"] = MemberEmail;
        }
        if (!string.IsNullOrEmpty(MemberAvatar))
        {
            d["member_avatar"] = MemberAvatar;
        }
        return d;
    }
}
