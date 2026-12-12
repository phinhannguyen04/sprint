using Devlane.Domain.Common;

namespace Devlane.Domain.ViewsPages;

public sealed class Page
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? DescriptionHtml { get; set; }
    public Guid OwnedById { get; set; }
    public Guid WorkspaceId { get; set; }
    public short AccessLevel { get; set; }
    public string? Color { get; set; }
    public Guid? ParentId { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public bool IsLocked { get; set; }
    public string? ViewProps { get; set; }
    public string? LogoProps { get; set; }
    public bool IsGlobal { get; set; }
    public Guid? MovedToPage { get; set; }
    public Guid? MovedToProject { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển trang thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name ?? "" };
        ViewJson.Put(d, "description_html", DescriptionHtml);
        d["owned_by_id"] = OwnedById;
        d["workspace_id"] = WorkspaceId;
        d["access"] = AccessLevel;
        ViewJson.Put(d, "color", Color);
        ViewJson.Put(d, "parent_id", ParentId);
        if (ArchivedAt is { } a)
        {
            d["archived_at"] = ViewJson.U(a);
        }
        d["is_locked"] = IsLocked;
        ViewJson.PutMap(d, "view_props", ViewProps);
        ViewJson.PutMap(d, "logo_props", LogoProps);
        d["is_global"] = IsGlobal;
        ViewJson.Put(d, "moved_to_page", MovedToPage);
        ViewJson.Put(d, "moved_to_project", MovedToProject);
        d["sort_order"] = SortOrder;
        d["created_at"] = ViewJson.U(CreatedAt);
        d["updated_at"] = ViewJson.U(UpdatedAt);
        ViewJson.Put(d, "created_by_id", CreatedById);
        ViewJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
