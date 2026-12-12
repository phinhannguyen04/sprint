using Devlane.Domain.Common;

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

    /// <summary>Chuyển liên kết GitHub thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["repo_issue_id"] = RepoIssueId,
            ["github_issue_id"] = GithubIssueId,
            ["issue_url"] = IssueUrl,
            ["issue_id"] = IssueId,
            ["repository_sync_id"] = RepositorySyncId,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["kind"] = Kind,
            ["state"] = State,
        };
        IntegrationJson.Put(d, "title", Title);
        d["draft"] = Draft;
        if (MergedAt is not null)
        {
            d["merged_at"] = IntegrationJson.U(MergedAt);
        }
        if (ClosedAt is not null)
        {
            d["closed_at"] = IntegrationJson.U(ClosedAt);
        }
        IntegrationJson.Put(d, "author_login", AuthorLogin);
        IntegrationJson.Put(d, "base_branch", BaseBranch);
        IntegrationJson.Put(d, "head_branch", HeadBranch);
        IntegrationJson.Put(d, "detection_source", DetectionSource);
        d["created_at"] = IntegrationJson.U(CreatedAt);
        d["updated_at"] = IntegrationJson.U(UpdatedAt);
        IntegrationJson.Put(d, "created_by_id", CreatedById);
        IntegrationJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
