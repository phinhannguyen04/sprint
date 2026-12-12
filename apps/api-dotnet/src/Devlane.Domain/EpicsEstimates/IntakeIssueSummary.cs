namespace Devlane.Domain.EpicsEstimates;

public sealed class IntakeIssueSummary
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public int SequenceId { get; set; }
    public string? Priority { get; set; }
    public DateTime CreatedAt { get; set; }
}
