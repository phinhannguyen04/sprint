using System.Text.Json.Nodes;
using Devlane.Domain.Common;

namespace Devlane.Domain.ViewsPages;

public sealed class IssueView
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Query { get; set; }
    public string? Filters { get; set; }
    public string? DisplayFilters { get; set; }
    public string? DisplayProperties { get; set; }
    public string? RichFilters { get; set; }
    public short AccessLevel { get; set; } = 1;
    public double SortOrder { get; set; } = 65535;
    public string? LogoProps { get; set; }
    public Guid OwnedById { get; set; }
    public bool IsLocked { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public bool IsFavorite { get; set; }

    /// <summary>Chuyển view thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        ViewJson.Put(d, "description", Description);
        d["query"] = ViewJson.Obj(Query) ?? new JsonObject();
        ViewJson.PutMap(d, "filters", Filters);
        ViewJson.PutMap(d, "display_filters", DisplayFilters);
        ViewJson.PutMap(d, "display_properties", DisplayProperties);
        ViewJson.PutMap(d, "rich_filters", RichFilters);
        d["access"] = AccessLevel;
        d["sort_order"] = SortOrder;
        ViewJson.PutMap(d, "logo_props", LogoProps);
        d["owned_by_id"] = OwnedById;
        d["is_locked"] = IsLocked;
        d["workspace_id"] = WorkspaceId;
        ViewJson.Put(d, "project_id", ProjectId);
        d["created_at"] = ViewJson.U(CreatedAt);
        d["updated_at"] = ViewJson.U(UpdatedAt);
        ViewJson.Put(d, "created_by_id", CreatedById);
        ViewJson.Put(d, "updated_by_id", UpdatedById);
        if (IsFavorite)
        {
            d["is_favorite"] = true;
        }
        return d;
    }
}
