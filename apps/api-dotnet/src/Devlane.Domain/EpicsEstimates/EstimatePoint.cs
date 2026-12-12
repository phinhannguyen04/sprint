namespace Devlane.Domain.EpicsEstimates;

public sealed class EstimatePoint
{
    public Guid Id { get; set; }
    public Guid EstimateId { get; set; }
    public int PointKey { get; set; }
    public string? Description { get; set; }
    public string PointValue { get; set; } = "";
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
