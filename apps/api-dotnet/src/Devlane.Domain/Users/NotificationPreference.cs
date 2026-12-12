namespace Devlane.Domain.Users;

public sealed class NotificationPreference
{
    public bool PropertyChange { get; set; } = true;
    public bool StateChange { get; set; } = true;
    public bool CommentEnabled { get; set; } = true;
    public bool Mention { get; set; } = true;
    public bool IssueCompleted { get; set; } = true;
    public bool EmailPropertyChange { get; set; } = true;
    public bool EmailStateChange { get; set; } = true;
    public bool EmailComment { get; set; } = true;
    public bool EmailMention { get; set; } = true;
    public bool EmailIssueCompleted { get; set; } = true;

    /// <summary>Chuyển tuỳ chọn thông báo thành dictionary các cờ bật/tắt.</summary>
    public object ToJson() => new Dictionary<string, bool>
    {
        ["property_change"] = PropertyChange,
        ["state_change"] = StateChange,
        ["comment"] = CommentEnabled,
        ["mention"] = Mention,
        ["issue_completed"] = IssueCompleted,
        ["email_property_change"] = EmailPropertyChange,
        ["email_state_change"] = EmailStateChange,
        ["email_comment"] = EmailComment,
        ["email_mention"] = EmailMention,
        ["email_issue_completed"] = EmailIssueCompleted,
    };
}
