namespace Devlane.Domain.Integrations;

public sealed class GithubIssueSyncRow
{
    public Guid Id { get; set; }
    public long RepoIssueId { get; set; }
    public long GithubIssueId { get; set; }
    public string IssueUrl { get; set; } = "";
    public Guid IssueId { get; set; }
    public Guid RepositorySyncId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Kind { get; set; } = "pull_request";
    public string State { get; set; } = "open";
    public string? Title { get; set; }
    public bool Draft { get; set; }
    public DateTime? MergedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? AuthorLogin { get; set; }
    public string? BaseBranch { get; set; }
    public string? HeadBranch { get; set; }
    public string? DetectionSource { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
