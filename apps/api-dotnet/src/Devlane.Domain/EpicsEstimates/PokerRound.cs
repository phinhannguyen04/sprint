namespace Devlane.Domain.EpicsEstimates;

// ===================== Planning poker =====================
public sealed class PokerRound
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid IssueId { get; set; }
    public string Status { get; set; } = "voting";
    public Guid StartedById { get; set; }
    public string? FinalValue { get; set; }
    public Guid? FinalEstimatePointId { get; set; }
    public DateTime? RevealedAt { get; set; }
    public DateTime? FinalizedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
