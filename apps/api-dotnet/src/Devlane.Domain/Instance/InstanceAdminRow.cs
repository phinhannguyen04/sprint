namespace Devlane.Domain.Instance;

public sealed class InstanceAdminRow
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public int Role { get; set; }
    public bool IsVerified { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UserEmail { get; set; }
    public string? UserDisplayName { get; set; }
}
