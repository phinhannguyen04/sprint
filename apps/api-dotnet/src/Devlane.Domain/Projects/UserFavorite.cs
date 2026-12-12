using Devlane.Domain.Common;

namespace Devlane.Domain.Projects;

public sealed class UserFavorite
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid EntityIdentifier { get; set; }
    public bool IsFolder { get; set; }
    public Guid? ParentId { get; set; }
    public double SortOrder { get; set; } = 65535;
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển mục yêu thích thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["name"] = Name,
            ["type"] = Type,
            ["entity_type"] = EntityType,
            ["entity_identifier"] = EntityIdentifier,
            ["is_folder"] = IsFolder,
        };
        ProjectJson.Put(d, "parent_id", ParentId);
        d["sort_order"] = SortOrder;
        d["workspace_id"] = WorkspaceId;
        ProjectJson.Put(d, "project_id", ProjectId);
        d["user_id"] = UserId;
        d["created_at"] = ProjectJson.U(CreatedAt);
        d["updated_at"] = ProjectJson.U(UpdatedAt);
        ProjectJson.Put(d, "created_by_id", CreatedById);
        ProjectJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
