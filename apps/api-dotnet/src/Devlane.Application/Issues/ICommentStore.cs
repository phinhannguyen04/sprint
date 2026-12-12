using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>CommentStore</c> in Devlane.Infrastructure.</summary>
public interface ICommentStore
{
    Task CreateAsync(IssueComment cm, CancellationToken ct = default);

    Task<IssueComment?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<List<IssueComment>> ListByIssueAsync(Guid issueId, CancellationToken ct = default);

    Task<List<IssueComment>> ListByCreatedByAsync(Guid userId, int limit, CancellationToken ct = default);

    Task UpdateAsync(IssueComment cm, CancellationToken ct = default);

    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);
}
