using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>PokerStore</c> in Devlane.Infrastructure.</summary>
public interface IPokerStore
{
    Task<PokerRound?> CurrentAsync(Guid issueId, CancellationToken ct);

    Task CreateRoundAsync(PokerRound r, CancellationToken ct);

    Task SaveRoundAsync(PokerRound r, CancellationToken ct);

    Task<List<PokerRound>> HistoryAsync(Guid issueId, int limit, CancellationToken ct);

    Task UpsertVoteAsync(Guid roundId, Guid userId, string value, CancellationToken ct);

    Task DeleteVoteAsync(Guid roundId, Guid userId, CancellationToken ct);

    Task<List<PokerVote>> VotesAsync(Guid roundId, CancellationToken ct);
}
