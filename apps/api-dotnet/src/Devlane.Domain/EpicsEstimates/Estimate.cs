using Devlane.Domain.Common;

namespace Devlane.Domain.EpicsEstimates;

// ===================== Estimates =====================
public sealed class Estimate
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Type { get; set; } = "categories";
    public bool LastUsed { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public List<EstimatePoint> Points { get; set; } = [];

    /// <summary>Chuyển bộ ước lượng thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["name"] = Name,
            ["description"] = Description ?? "",
            ["type"] = Type,
            ["last_used"] = LastUsed,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["created_at"] = EpicJson.U(CreatedAt),
            ["updated_at"] = EpicJson.U(UpdatedAt),
        };
        EpicJson.Put(d, "created_by_id", CreatedById);
        EpicJson.Put(d, "updated_by_id", UpdatedById);
        d["points"] = Points.Select(p => p.ToJson()).ToList();
        return d;
    }
}
