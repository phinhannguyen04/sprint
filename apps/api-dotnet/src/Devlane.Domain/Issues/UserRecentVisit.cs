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
}
