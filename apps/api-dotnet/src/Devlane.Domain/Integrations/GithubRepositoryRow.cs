namespace Devlane.Domain.Integrations;

public sealed class GithubRepositoryRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Url { get; set; }
    public string? Config { get; set; }
    public long RepositoryId { get; set; }
    public string Owner { get; set; } = "";
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
