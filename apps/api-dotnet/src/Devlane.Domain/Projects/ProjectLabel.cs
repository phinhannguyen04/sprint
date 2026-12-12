using Devlane.Domain.Common;

namespace Devlane.Domain.Projects;

public sealed class ProjectLabel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ParentId { get; set; }
    public string? Color { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Chuyển nhãn thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        ProjectJson.Put(d, "description", Description);
        ProjectJson.Put(d, "project_id", ProjectId);
        d["workspace_id"] = WorkspaceId;
        ProjectJson.Put(d, "parent_id", ParentId);
        ProjectJson.Put(d, "color", Color);
        d["sort_order"] = SortOrder;
        d["created_at"] = ProjectJson.U(CreatedAt);
        d["updated_at"] = ProjectJson.U(UpdatedAt);
        return d;
    }
}
