using System.Text.Json.Serialization;

namespace Devlane.Application.Integrations;

/// <summary>Dữ liệu trả về của liên kết pull request/issue GitHub.</summary>
public sealed record GithubIssueSyncResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("repo_issue_id")]
    public long RepoIssueId { get; init; }

    [JsonPropertyName("github_issue_id")]
    public long GithubIssueId { get; init; }

    [JsonPropertyName("issue_url")]
    public string IssueUrl { get; init; } = null!;

    [JsonPropertyName("issue_id")]
    public Guid IssueId { get; init; }

    [JsonPropertyName("repository_sync_id")]
    public Guid RepositorySyncId { get; init; }

    [JsonPropertyName("project_id")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("workspace_id")]
    public Guid WorkspaceId { get; init; }

    [JsonPropertyName("kind")]
    public string Kind { get; init; } = null!;

    [JsonPropertyName("state")]
    public string State { get; init; } = null!;

    [JsonPropertyName("title")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Title { get; init; }

    [JsonPropertyName("draft")]
    public bool Draft { get; init; }

    [JsonPropertyName("merged_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? MergedAt { get; init; }

    [JsonPropertyName("closed_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? ClosedAt { get; init; }

    [JsonPropertyName("author_login")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AuthorLogin { get; init; }

    [JsonPropertyName("base_branch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BaseBranch { get; init; }

    [JsonPropertyName("head_branch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HeadBranch { get; init; }

    [JsonPropertyName("detection_source")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DetectionSource { get; init; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; init; }

    [JsonPropertyName("created_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CreatedById { get; init; }

    [JsonPropertyName("updated_by_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? UpdatedById { get; init; }
}
