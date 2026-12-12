using System.Text.Json.Nodes;
using Devlane.Api.Features.Projects;

namespace Devlane.Api.Features.CyclesModules;

public enum CmError { NotFound, InvalidDates, InvalidTarget, IssueNotFound }

public sealed class CmException(CmError code) : Exception(code.ToString()) { public CmError Code { get; } = code; }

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

    public bool HasSnapshot()
    {
        if (string.IsNullOrWhiteSpace(ProgressSnapshot)) return false;
        try { return JsonNode.Parse(ProgressSnapshot) is JsonObject o && o.Count > 0; } catch { return false; }
    }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        J.Put(d, "description", Description);
        if (StartDate is { } s) d["start_date"] = J.U(s);
        if (EndDate is { } e) d["end_date"] = J.U(e);
        d["status"] = Status ?? "";
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        if (IssueCount != 0) d["issue_count"] = IssueCount;
        d["created_at"] = J.U(CreatedAt);
        d["updated_at"] = J.U(UpdatedAt);
        J.Put(d, "created_by_id", CreatedById);
        d["owned_by_id"] = OwnedById;
        J.Put(d, "updated_by_id", UpdatedById);
        d["sort_order"] = SortOrder;
        if (ArchivedAt is { } a) d["archived_at"] = J.U(a);
        d["timezone"] = Timezone ?? "";
        d["version"] = Version;
        if (HasSnapshot()) d["progress_snapshot"] = JsonNode.Parse(ProgressSnapshot!);
        return d;
    }
}

/// <summary>Port of model.Module (member_ids and issue_count are filled by the service).</summary>
public sealed class Module
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public string? Status { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public int IssueCount { get; set; }
    public Guid? LeadId { get; set; }
    public List<Guid> MemberIds { get; set; } = [];
    public double SortOrder { get; set; } = 65535;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        J.Put(d, "description", Description);
        if (StartDate is { } s) d["start_date"] = J.U(s);
        if (TargetDate is { } t) d["target_date"] = J.U(t);
        d["status"] = Status ?? "";
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        if (IssueCount != 0) d["issue_count"] = IssueCount;
        J.Put(d, "lead_id", LeadId);
        d["member_ids"] = MemberIds;
        d["sort_order"] = SortOrder;
        d["created_at"] = J.U(CreatedAt);
        d["updated_at"] = J.U(UpdatedAt);
        J.Put(d, "created_by_id", CreatedById);
        J.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class ModuleLink
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public Guid ModuleId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["title"] = Title, ["url"] = Url, ["module_id"] = ModuleId, ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId,
            ["created_at"] = J.U(CreatedAt), ["updated_at"] = J.U(UpdatedAt),
        };
        J.Put(d, "created_by_id", CreatedById);
        J.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
