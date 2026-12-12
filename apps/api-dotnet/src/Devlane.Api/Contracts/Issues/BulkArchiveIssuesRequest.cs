namespace Devlane.Api.Contracts.Issues;

/// <summary>Body lưu trữ nhiều issue.</summary>
public sealed class BulkArchiveIssuesRequest
{
    public List<Guid>? IssueIds { get; init; }
    public bool? Archived { get; init; }
}
