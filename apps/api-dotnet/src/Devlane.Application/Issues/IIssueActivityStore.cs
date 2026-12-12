using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>IssueActivityStore</c> in Devlane.Infrastructure.</summary>
public interface IIssueActivityStore
{
    /// <summary>Ghi một hoạt động của issue.</summary>
    Task CreateAsync(IssueActivity a, CancellationToken ct = default);

    /// <summary>Liệt kê hoạt động của issue theo thời gian.</summary>
    Task<List<IssueActivity>> ListByIssueAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Liệt kê các hoạt động gần nhất của một người dùng.</summary>
    Task<List<IssueActivity>> ListByActorAsync(Guid actorId, int limit, CancellationToken ct = default);
}
