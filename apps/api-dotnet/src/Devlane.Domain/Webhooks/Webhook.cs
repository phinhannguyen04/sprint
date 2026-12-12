namespace Devlane.Domain.Webhooks;

public sealed class Webhook
{
    public Guid Id { get; set; }
    public string Url { get; set; } = "";
    public string? SecretKey { get; set; }
    public bool IsActive { get; set; }
    public bool Project { get; set; }
    public bool Issue { get; set; }
    public bool Module { get; set; }
    public bool Cycle { get; set; }
    public bool IssueComment { get; set; }
    public bool IsInternal { get; set; }
    public string Version { get; set; } = "v1";
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
