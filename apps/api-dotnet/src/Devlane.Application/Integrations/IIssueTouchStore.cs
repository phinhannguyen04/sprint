namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>IssueTouchStore</c> in Devlane.Infrastructure.</summary>
public interface IIssueTouchStore
{
    Task<bool> ExistsInProjectAsync(Guid issueId, Guid projectId, CancellationToken ct);

    Task<IssueHandle?> GetByProjectAndSequenceAsync(Guid projectId, int sequence, CancellationToken ct);

    Task CreateCommentAsync(IssueHandle issue, string html, CancellationToken ct);

    Task SetStateAsync(Guid issueId, Guid stateId, CancellationToken ct);
}
