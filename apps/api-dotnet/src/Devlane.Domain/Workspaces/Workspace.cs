namespace Devlane.Domain.Workspaces;

public sealed class Workspace
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Logo { get; set; }
    public string Slug { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid OwnerId { get; set; }
    public Guid? UpdatedById { get; set; }
    public string? OrganizationSize { get; set; }
    public string Timezone { get; set; } = "UTC";
    public string? BackgroundColor { get; set; }

    /// <summary>JSON shape of the Go model (omitempty fields are dropped when empty).</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["name"] = Name,
            ["slug"] = Slug,
            ["created_at"] = CreatedAt,
            ["updated_at"] = UpdatedAt,
            ["owner_id"] = OwnerId,
            ["timezone"] = Timezone,
        };
        if (!string.IsNullOrEmpty(Logo))
        {
            d["logo"] = Logo;
        }
        if (CreatedById is not null)
        {
            d["created_by_id"] = CreatedById;
        }
        if (UpdatedById is not null)
        {
            d["updated_by_id"] = UpdatedById;
        }
        if (!string.IsNullOrEmpty(OrganizationSize))
        {
            d["organization_size"] = OrganizationSize;
        }
        if (!string.IsNullOrEmpty(BackgroundColor))
        {
            d["background_color"] = BackgroundColor;
        }
        return d;
    }
}
