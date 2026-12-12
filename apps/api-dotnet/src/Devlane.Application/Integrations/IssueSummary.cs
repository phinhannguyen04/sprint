namespace Devlane.Application.Integrations;

public sealed class IssueSummary
{
    public Guid IssueId { get; set; }
    public int Total { get; set; }
    public int Open { get; set; }
    public int Merged { get; set; }
    public int Closed { get; set; }
    public int Draft { get; set; }
    public string LatestState { get; set; } = "";

    /// <summary>Chuyển số liệu tổng hợp thành object JSON.</summary>
    public Dictionary<string, object?> ToJson() => new()
    {
        ["issue_id"] = IssueId,
        ["total"] = Total,
        ["open"] = Open,
        ["merged"] = Merged,
        ["closed"] = Closed,
        ["draft"] = Draft,
        ["latest_state"] = LatestState,
    };
}
