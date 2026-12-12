using Devlane.Domain.Common;

namespace Devlane.Domain.Projects;

/// <summary>Port of model.State (table "states"; Oracle columns "group" and "default" are quoted reserved words).</summary>
public sealed class ProjectState
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Color { get; set; } = "";
    public string? Slug { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public double Sequence { get; set; } = 65535;
    public string? Group { get; set; } = "backlog";
    public bool Default { get; set; }

    /// <summary>Chuyển trạng thái thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        ProjectJson.Put(d, "description", Description);
        d["color"] = Color;
        ProjectJson.Put(d, "slug", Slug);
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["created_at"] = ProjectJson.U(CreatedAt);
        d["updated_at"] = ProjectJson.U(UpdatedAt);
        d["sequence"] = Sequence;
        d["group"] = Group ?? "";
        d["default"] = Default;
        return d;
    }
}
