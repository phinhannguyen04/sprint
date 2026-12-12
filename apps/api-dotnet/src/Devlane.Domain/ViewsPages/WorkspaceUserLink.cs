using Devlane.Domain.Common;

namespace Devlane.Domain.ViewsPages;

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

    /// <summary>Chuyển liên kết nhanh thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id };
        ViewJson.Put(d, "title", Title);
        d["url"] = Url;
        ViewJson.PutMap(d, "metadata", Metadata);
        d["owner_id"] = OwnerId;
        d["workspace_id"] = WorkspaceId;
        ViewJson.Put(d, "project_id", ProjectId);
        d["created_at"] = ViewJson.U(CreatedAt);
        d["updated_at"] = ViewJson.U(UpdatedAt);
        ViewJson.Put(d, "created_by_id", CreatedById);
        ViewJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
