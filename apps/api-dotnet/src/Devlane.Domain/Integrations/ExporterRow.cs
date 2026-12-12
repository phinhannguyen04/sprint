using Devlane.Domain.Common;

namespace Devlane.Domain.Integrations;

public sealed class ExporterRow
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string Type { get; set; } = "issue_exports";
    public string Provider { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Reason { get; set; }
    public string? Filters { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid InitiatedById { get; set; }

    /// <summary>Chuyển bản ghi xuất dữ liệu thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>();
        d["id"] = Id;
        IntegrationJson.Put(d, "name", Name);
        d["type"] = Type;
        d["provider"] = Provider;
        d["status"] = Status;
        IntegrationJson.Put(d, "reason", Reason);
        IntegrationJson.PutObj(d, "filters", IntegrationJson.Obj(Filters));
        d["created_at"] = IntegrationJson.U(CreatedAt);
        d["updated_at"] = IntegrationJson.U(UpdatedAt);
        d["workspace_id"] = WorkspaceId;
        d["initiated_by_id"] = InitiatedById;
        return d;
    }
}
