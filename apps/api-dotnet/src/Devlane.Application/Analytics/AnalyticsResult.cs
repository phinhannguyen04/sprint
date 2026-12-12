namespace Devlane.Application.Analytics;

public sealed class AnalyticsResult
{
    public Dictionary<string, long> ByState { get; } = new();
    public Dictionary<string, long> ByPriority { get; } = new();
    public Dictionary<string, long> ByAssignee { get; } = new();
    public Dictionary<string, long> ByLabel { get; } = new();
    public List<object> Trend { get; } = new();

    /// <summary>Chuyển kết quả phân tích thành object JSON với các nhóm theo trạng thái, độ ưu tiên, người nhận, nhãn và xu hướng.</summary>
    public object ToJson() => new Dictionary<string, object?>
    {
        ["by_state"] = ByState,
        ["by_priority"] = ByPriority,
        ["by_assignee"] = ByAssignee,
        ["by_label"] = ByLabel,
        ["trend"] = Trend,
    };
}
