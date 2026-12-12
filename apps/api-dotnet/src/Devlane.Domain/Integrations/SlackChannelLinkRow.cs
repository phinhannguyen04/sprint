namespace Devlane.Domain.Integrations;

public sealed class SlackChannelLinkRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceIntegrationId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string? ChannelId { get; set; }
    public string? ChannelName { get; set; }
    public string? Events { get; set; }
    public Guid ActorId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
