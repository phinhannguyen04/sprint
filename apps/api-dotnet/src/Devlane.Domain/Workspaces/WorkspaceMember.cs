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
}
