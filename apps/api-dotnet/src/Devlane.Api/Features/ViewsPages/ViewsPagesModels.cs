using System.Text.Json.Nodes;

namespace Devlane.Api.Features.ViewsPages;

internal static class VJ
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static DateTime? U(DateTime? d) => d is null ? null : U(d.Value);

    /// <summary>Parses stored JSON text into an object; null when absent/invalid/not an object.</summary>
    public static JsonObject? Obj(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        try { return JsonNode.Parse(s) as JsonObject; } catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Go's `omitempty` on a map: emit only when non-empty.</summary>
    public static void PutMap(Dictionary<string, object?> d, string key, string? json)
    {
        var o = Obj(json);
        if (o is { Count: > 0 }) d[key] = o;
    }

    public static void Put(Dictionary<string, object?> d, string key, string? v) { if (!string.IsNullOrEmpty(v)) d[key] = v; }
    public static void Put(Dictionary<string, object?> d, string key, Guid? v) { if (v is not null) d[key] = v; }
}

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

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        VJ.Put(d, "description", Description);
        d["query"] = VJ.Obj(Query) ?? new JsonObject();
        VJ.PutMap(d, "filters", Filters);
        VJ.PutMap(d, "display_filters", DisplayFilters);
        VJ.PutMap(d, "display_properties", DisplayProperties);
        VJ.PutMap(d, "rich_filters", RichFilters);
        d["access"] = AccessLevel;
        d["sort_order"] = SortOrder;
        VJ.PutMap(d, "logo_props", LogoProps);
        d["owned_by_id"] = OwnedById;
        d["is_locked"] = IsLocked;
        d["workspace_id"] = WorkspaceId;
        VJ.Put(d, "project_id", ProjectId);
        d["created_at"] = VJ.U(CreatedAt);
        d["updated_at"] = VJ.U(UpdatedAt);
        VJ.Put(d, "created_by_id", CreatedById);
        VJ.Put(d, "updated_by_id", UpdatedById);
        if (IsFavorite) d["is_favorite"] = true;
        return d;
    }
}

public static class PageAccess
{
    public const short Public = 0, Private = 1;
}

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

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name ?? "" };
        VJ.Put(d, "description_html", DescriptionHtml);
        d["owned_by_id"] = OwnedById;
        d["workspace_id"] = WorkspaceId;
        d["access"] = AccessLevel;
        VJ.Put(d, "color", Color);
        VJ.Put(d, "parent_id", ParentId);
        if (ArchivedAt is { } a) d["archived_at"] = VJ.U(a);
        d["is_locked"] = IsLocked;
        VJ.PutMap(d, "view_props", ViewProps);
        VJ.PutMap(d, "logo_props", LogoProps);
        d["is_global"] = IsGlobal;
        VJ.Put(d, "moved_to_page", MovedToPage);
        VJ.Put(d, "moved_to_project", MovedToProject);
        d["sort_order"] = SortOrder;
        d["created_at"] = VJ.U(CreatedAt);
        d["updated_at"] = VJ.U(UpdatedAt);
        VJ.Put(d, "created_by_id", CreatedById);
        VJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class PageVersion
{
    public Guid Id { get; set; }
    public Guid PageId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid OwnedById { get; set; }
    public DateTime LastSavedAt { get; set; }
    public string? DescriptionHtml { get; set; }
    public string? DescriptionStripped { get; set; }
    public string? DescriptionJson { get; set; }
    public string? SubPagesData { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["page_id"] = PageId, ["workspace_id"] = WorkspaceId, ["owned_by_id"] = OwnedById, ["last_saved_at"] = VJ.U(LastSavedAt),
        };
        VJ.Put(d, "description_html", DescriptionHtml);
        VJ.Put(d, "description_stripped", DescriptionStripped);
        VJ.PutMap(d, "description_json", DescriptionJson);
        VJ.PutMap(d, "sub_pages_data", SubPagesData);
        d["created_at"] = VJ.U(CreatedAt);
        d["updated_at"] = VJ.U(UpdatedAt);
        return d;
    }
}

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

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name, ["color"] = Color };
        VJ.Put(d, "description", Description);
        d["sort_order"] = SortOrder;
        d["workspace_id"] = WorkspaceId;
        d["owner_id"] = OwnerId;
        d["created_at"] = VJ.U(CreatedAt);
        d["updated_at"] = VJ.U(UpdatedAt);
        VJ.Put(d, "created_by_id", CreatedById);
        VJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class WorkspaceUserLink
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string Url { get; set; } = "";
    public string? Metadata { get; set; }
    public Guid OwnerId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id };
        VJ.Put(d, "title", Title);
        d["url"] = Url;
        VJ.PutMap(d, "metadata", Metadata);
        d["owner_id"] = OwnerId;
        d["workspace_id"] = WorkspaceId;
        VJ.Put(d, "project_id", ProjectId);
        d["created_at"] = VJ.U(CreatedAt);
        d["updated_at"] = VJ.U(UpdatedAt);
        VJ.Put(d, "created_by_id", CreatedById);
        VJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
