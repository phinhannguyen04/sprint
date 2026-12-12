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
}
