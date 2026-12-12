namespace Devlane.Domain.Integrations;

public sealed class GithubRepositorySyncRow
{
    public Guid Id { get; set; }
    public Guid RepositoryId { get; set; }
    public Guid ActorId { get; set; }
    public Guid WorkspaceIntegrationId { get; set; }
    public Guid? LabelId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public bool AutoLink { get; set; }
    public bool AutoCloseOnMerge { get; set; }
    public Guid? InProgressStateId { get; set; }
    public Guid? DoneStateId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
