namespace Devlane.Application.Analytics;

public sealed class ExportRow
{
    public string Id { get; set; } = ""; public string? Name { get; set; }
    public string? State { get; set; }
    public string? Priority { get; set; }
    public string? Assignee { get; set; }
    public string? Labels { get; set; }
}
