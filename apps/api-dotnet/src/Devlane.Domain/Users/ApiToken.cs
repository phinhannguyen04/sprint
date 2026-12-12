namespace Devlane.Domain.Users;

public sealed class ApiToken
{
    public Guid Id { get; set; }
    public string Label { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastUsed { get; set; }
    public Guid UserId { get; set; }
    public Guid? WorkspaceId { get; set; }
    public DateTime? ExpiredAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
