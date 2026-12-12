using Devlane.Domain.Common;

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

    /// <summary>Chuyển điểm ước lượng thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["estimate_id"] = EstimateId,
            ["key"] = PointKey,
            ["description"] = Description ?? "",
            ["value"] = PointValue,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["created_at"] = EpicJson.U(CreatedAt),
            ["updated_at"] = EpicJson.U(UpdatedAt),
        };
        EpicJson.Put(d, "created_by_id", CreatedById);
        EpicJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
