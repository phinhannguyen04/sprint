namespace Devlane.Domain.Integrations;

public sealed class IntegrationRow
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Provider { get; set; } = "";
    public int Network { get; set; }
    public string? Description { get; set; }
    public string? Author { get; set; }
    public string? WebhookUrl { get; set; }
    public string? RedirectUrl { get; set; }
    public string? Metadata { get; set; }
    public bool Verified { get; set; }
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
