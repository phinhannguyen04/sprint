using System.Text.Json.Nodes;
using Devlane.Domain.Common;

namespace Devlane.Domain.CyclesModules;

/// <summary>Port of model.Cycle.</summary>
public sealed class Cycle
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Status { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public int IssueCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid OwnedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public double SortOrder { get; set; } = 65535;
    public DateTime? ArchivedAt { get; set; }
    public string? Timezone { get; set; } = "UTC";
    public int Version { get; set; } = 1;
    /// <summary>Raw JSON text of progress_snapshot (null/"{}" until completed).</summary>
    public string? ProgressSnapshot { get; set; }

    /// <summary>Kiểm tra cycle đã có snapshot tiến độ hay chưa.</summary>
    public bool HasSnapshot()
    {
        if (string.IsNullOrWhiteSpace(ProgressSnapshot))
        {
            return false;
        }
        try
        {
            return JsonNode.Parse(ProgressSnapshot) is JsonObject o && o.Count > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Chuyển cycle thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        ProjectJson.Put(d, "description", Description);
        if (StartDate is { } s)
        {
            d["start_date"] = ProjectJson.U(s);
        }
        if (EndDate is { } e)
        {
            d["end_date"] = ProjectJson.U(e);
        }
        d["status"] = Status ?? "";
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        if (IssueCount != 0)
        {
            d["issue_count"] = IssueCount;
        }
        d["created_at"] = ProjectJson.U(CreatedAt);
        d["updated_at"] = ProjectJson.U(UpdatedAt);
        ProjectJson.Put(d, "created_by_id", CreatedById);
        d["owned_by_id"] = OwnedById;
        ProjectJson.Put(d, "updated_by_id", UpdatedById);
        d["sort_order"] = SortOrder;
        if (ArchivedAt is { } a)
        {
            d["archived_at"] = ProjectJson.U(a);
        }
        d["timezone"] = Timezone ?? "";
        d["version"] = Version;
        if (HasSnapshot())
        {
            d["progress_snapshot"] = JsonNode.Parse(ProgressSnapshot!);
        }
        return d;
    }
}
