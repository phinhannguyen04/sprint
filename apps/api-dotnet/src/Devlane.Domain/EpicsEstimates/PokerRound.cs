using Devlane.Domain.Common;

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

    /// <summary>Chuyển vòng poker thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["workspace_id"] = WorkspaceId,
            ["project_id"] = ProjectId,
            ["issue_id"] = IssueId,
            ["status"] = Status,
            ["started_by_id"] = StartedById,
        };
        if (FinalValue is not null)
        {
            d["final_value"] = FinalValue;
        }
        EpicJson.Put(d, "final_estimate_point_id", FinalEstimatePointId);
        EpicJson.Put(d, "revealed_at", RevealedAt);
        EpicJson.Put(d, "finalized_at", FinalizedAt);
        d["created_at"] = EpicJson.U(CreatedAt);
        d["updated_at"] = EpicJson.U(UpdatedAt);
        return d;
    }
}
