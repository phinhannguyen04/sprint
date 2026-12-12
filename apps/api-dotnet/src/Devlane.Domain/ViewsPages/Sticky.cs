using Devlane.Domain.Common;

namespace Devlane.Domain.ViewsPages;

public sealed class Sticky
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#0d0d0d";
    public string? Description { get; set; }
    public double SortOrder { get; set; } = 65535;
    public Guid WorkspaceId { get; set; }
    public Guid OwnerId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển sticky thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name, ["color"] = Color };
        ViewJson.Put(d, "description", Description);
        d["sort_order"] = SortOrder;
        d["workspace_id"] = WorkspaceId;
        d["owner_id"] = OwnerId;
        d["created_at"] = ViewJson.U(CreatedAt);
        d["updated_at"] = ViewJson.U(UpdatedAt);
        ViewJson.Put(d, "created_by_id", CreatedById);
        ViewJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
