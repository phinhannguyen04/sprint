using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>CommentReactionStore</c> in Devlane.Infrastructure.</summary>
public interface ICommentReactionStore
{
    Task<List<Reaction>> ListByCommentAsync(Guid commentId, CancellationToken ct = default);

    Task<bool> AddAsync(Reaction r, CancellationToken ct = default);

    Task RemoveAsync(Guid commentId, Guid actorId, string reaction, CancellationToken ct = default);
}
