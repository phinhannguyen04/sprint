namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Body thêm issue vào epic.</summary>
public sealed class EpicIssueRequest
{
    public Guid? IssueId { get; init; }
}
