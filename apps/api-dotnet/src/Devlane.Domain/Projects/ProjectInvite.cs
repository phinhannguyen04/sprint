namespace Devlane.Domain.Projects;

public sealed class ProjectInvite
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Email { get; set; } = "";
    public bool Accepted { get; set; }
    public string Token { get; set; } = "";
    public string? Message { get; set; }
    public DateTime? RespondedAt { get; set; }
    public short Role { get; set; } = 10;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
