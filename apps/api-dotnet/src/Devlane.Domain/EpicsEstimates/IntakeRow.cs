using System.Text.Json.Nodes;
using Devlane.Domain.Common;

namespace Devlane.Domain.EpicsEstimates;

// ===================== Intake =====================
public sealed class IntakeRow
{
    public Guid Id { get; set; }
    public Guid IntakeId { get; set; }
    public Guid IssueId { get; set; }
    public int Status { get; set; }
    public DateTime? SnoozedTill { get; set; }
    public Guid? DuplicateToId { get; set; }
    public string? Source { get; set; }
    public string? SourceEmail { get; set; }
    public string? ExternalSource { get; set; }
    public string? ExternalId { get; set; }
    public string? Extra { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển mục intake thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["intake_id"] = IntakeId, ["issue_id"] = IssueId, ["status"] = Status };
        EpicJson.Put(d, "snoozed_till", SnoozedTill);
        EpicJson.Put(d, "duplicate_to_id", DuplicateToId);
        d["source"] = Source ?? "";
        EpicJson.Put(d, "source_email", SourceEmail);
        EpicJson.Put(d, "external_source", ExternalSource);
        EpicJson.Put(d, "external_id", ExternalId);
        if (!string.IsNullOrWhiteSpace(Extra))
        {
            try
            {
                var n = JsonNode.Parse(Extra);
                if (n is JsonObject o && o.Count > 0)
                {
                    d["extra"] = n;
                }

            }
            catch (Exception) { /* ignore */ }
        }
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["created_at"] = EpicJson.U(CreatedAt);
        d["updated_at"] = EpicJson.U(UpdatedAt);
        EpicJson.Put(d, "created_by_id", CreatedById);
        EpicJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
