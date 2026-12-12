using Devlane.Domain.Common;

namespace Devlane.Domain.Issues;

public sealed class DescriptionVersion
{
    public Guid Id { get; set; }
    public Guid IssueId { get; set; }
    public string? DescriptionHtml { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? OwnedById { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Chuyển phiên bản mô tả thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["issue_id"] = IssueId, ["description_html"] = DescriptionHtml ?? "" };
        IssueJson.Put(d, "created_by_id", CreatedById);
        IssueJson.Put(d, "owned_by_id", OwnedById);
        d["created_at"] = IssueJson.U(CreatedAt);
        return d;
    }
}
