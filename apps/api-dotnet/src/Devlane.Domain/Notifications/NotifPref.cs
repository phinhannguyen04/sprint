namespace Devlane.Domain.Notifications;

public sealed class NotifPref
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

    /// <summary>Whether this preference permits a notification of the given sender category on a channel.</summary>
    public bool Allows(string sender, bool email) => sender switch
    {
        NotifSender.Mentioned => email ? EmailMention : Mention,
        NotifSender.Commented => email ? EmailComment : CommentEnabled,
        NotifSender.StateChanged => email ? EmailStateChange : StateChange,
        NotifSender.Subscribed or NotifSender.Assigned => email ? EmailPropertyChange : PropertyChange,
        _ => true,
    };
}
