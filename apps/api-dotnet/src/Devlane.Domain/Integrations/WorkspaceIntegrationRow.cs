namespace Devlane.Domain.Integrations;

public sealed class WorkspaceIntegrationRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ActorId { get; set; }
    public Guid IntegrationId { get; set; }
    public Guid? ApiTokenId { get; set; }
    public string? Metadata { get; set; }
    public string? Config { get; set; }
    public long? InstallationId { get; set; }
    public string? AccountLogin { get; set; }
    public string? AccountType { get; set; }
    public string? AccountAvatarUrl { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public string? Provider { get; set; }
}
