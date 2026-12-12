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
}
