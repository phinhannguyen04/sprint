using Devlane.Domain.Common;

namespace Devlane.Domain.Integrations;

public sealed class ImporterRow
{
    public Guid Id { get; set; }
    public string Service { get; set; } = "";
    public string Status { get; set; } = "queued";
    public string? Metadata { get; set; }
    public string? Config { get; set; }
    public string? Data { get; set; }
    public int TotalCount { get; set; }
    public int ProcessedCount { get; set; }
    public int ErrorCount { get; set; }
    public string? ErrorMessage { get; set; }
    public string? SourceFilename { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid InitiatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển lượt nhập thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["service"] = Service, ["status"] = Status };
        IntegrationJson.PutObj(d, "metadata", IntegrationJson.Obj(Metadata));
        IntegrationJson.PutObj(d, "config", IntegrationJson.Obj(Config));
        d["total_count"] = TotalCount;
        d["processed_count"] = ProcessedCount;
        d["error_count"] = ErrorCount;
        IntegrationJson.Put(d, "error_message", ErrorMessage);
        IntegrationJson.Put(d, "source_filename", SourceFilename);
        IntegrationJson.Put(d, "project_id", ProjectId);
        d["workspace_id"] = WorkspaceId;
        d["initiated_by_id"] = InitiatedById;
        d["created_at"] = IntegrationJson.U(CreatedAt);
        d["updated_at"] = IntegrationJson.U(UpdatedAt);
        IntegrationJson.Put(d, "created_by_id", CreatedById);
        IntegrationJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
