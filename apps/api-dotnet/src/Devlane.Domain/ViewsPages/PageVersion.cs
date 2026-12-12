using Devlane.Domain.Common;

namespace Devlane.Domain.ViewsPages;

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

    /// <summary>Chuyển phiên bản trang thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["page_id"] = PageId,
            ["workspace_id"] = WorkspaceId,
            ["owned_by_id"] = OwnedById,
            ["last_saved_at"] = ViewJson.U(LastSavedAt),
        };
        ViewJson.Put(d, "description_html", DescriptionHtml);
        ViewJson.Put(d, "description_stripped", DescriptionStripped);
        ViewJson.PutMap(d, "description_json", DescriptionJson);
        ViewJson.PutMap(d, "sub_pages_data", SubPagesData);
        d["created_at"] = ViewJson.U(CreatedAt);
        d["updated_at"] = ViewJson.U(UpdatedAt);
        return d;
    }
}
