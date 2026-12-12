using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>IssueActivityStore</c> in Devlane.Infrastructure.</summary>
public interface IIssueActivityStore
{
    Task CreateAsync(IssueActivity a, CancellationToken ct = default);

    Task<List<IssueActivity>> ListByIssueAsync(Guid issueId, CancellationToken ct = default);

    Task<List<IssueActivity>> ListByActorAsync(Guid actorId, int limit, CancellationToken ct = default);
}
