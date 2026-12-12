namespace Devlane.Domain.EpicsEstimates;

public sealed class PokerVote
{
    public Guid UserId { get; set; }
    public string VoteValue { get; set; } = "";
}
