namespace Devlane.Api.Contracts.Issues;

/// <summary>Body cập nhật nhiều issue.</summary>
public sealed class BulkUpdateIssuesRequest
{
    public List<Guid>? IssueIds { get; init; }
    public string? Priority { get; init; }
    public Guid? StateId { get; init; }
}
