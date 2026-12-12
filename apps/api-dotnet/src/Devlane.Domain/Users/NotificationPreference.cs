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
}
