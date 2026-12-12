using System.Text.Json.Serialization;

namespace Devlane.Application.Notifications;

/// <summary>Dữ liệu trả về của tuỳ chọn thông báo theo phạm vi.</summary>
public sealed record NotifPrefResponse
{
    [JsonPropertyName("property_change")]
    public bool PropertyChange { get; init; }

    [JsonPropertyName("state_change")]
    public bool StateChange { get; init; }

    [JsonPropertyName("comment")]
    public bool Comment { get; init; }

    [JsonPropertyName("mention")]
    public bool Mention { get; init; }

    [JsonPropertyName("issue_completed")]
    public bool IssueCompleted { get; init; }

    [JsonPropertyName("email_property_change")]
    public bool EmailPropertyChange { get; init; }

    [JsonPropertyName("email_state_change")]
    public bool EmailStateChange { get; init; }

    [JsonPropertyName("email_comment")]
    public bool EmailComment { get; init; }

    [JsonPropertyName("email_mention")]
    public bool EmailMention { get; init; }

    [JsonPropertyName("email_issue_completed")]
    public bool EmailIssueCompleted { get; init; }
}
