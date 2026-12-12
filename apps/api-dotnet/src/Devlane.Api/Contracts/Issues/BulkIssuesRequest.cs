namespace Devlane.Api.Contracts.Issues;

/// <summary>Body chứa danh sách issue cho thao tác hàng loạt.</summary>
public sealed class BulkIssuesRequest
{
    public List<Guid>? IssueIds { get; init; }
}
