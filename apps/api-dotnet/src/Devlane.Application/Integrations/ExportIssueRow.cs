namespace Devlane.Application.Integrations;

public sealed class ExportIssueRow
{
    public string Name { get; set; } = "";
    public string? Priority { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public int SequenceId { get; set; }
    public Guid? StateId { get; set; }
    public DateTime CreatedAt { get; set; }
}
