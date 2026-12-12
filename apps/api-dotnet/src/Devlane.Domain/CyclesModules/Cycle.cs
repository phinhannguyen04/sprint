using System.Text.Json.Nodes;

namespace Devlane.Domain.CyclesModules;

/// <summary>Cycle của project.</summary>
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
}
