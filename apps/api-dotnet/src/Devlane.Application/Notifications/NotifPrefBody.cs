using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

public sealed record NotifPrefBody(bool? PropertyChange, bool? StateChange, bool? Comment, bool? Mention, bool? IssueCompleted,
    bool? EmailPropertyChange, bool? EmailStateChange, bool? EmailComment, bool? EmailMention, bool? EmailIssueCompleted)
{
    /// <summary>Áp các giá trị được gửi lên vào tuỳ chọn thông báo.</summary>
    public void ApplyTo(NotifPref p)
    {
        if (PropertyChange is { } a)
        {
            p.PropertyChange = a;
        }
        if (StateChange is { } b)
        {
            p.StateChange = b;
        }
        if (Comment is { } c)
        {
            p.CommentEnabled = c;
        }
        if (Mention is { } d)
        {
            p.Mention = d;
        }
        if (IssueCompleted is { } e)
        {
            p.IssueCompleted = e;
        }
        if (EmailPropertyChange is { } f)
        {
            p.EmailPropertyChange = f;
        }
        if (EmailStateChange is { } g)
        {
            p.EmailStateChange = g;
        }
        if (EmailComment is { } h)
        {
            p.EmailComment = h;
        }
        if (EmailMention is { } i)
        {
            p.EmailMention = i;
        }
        if (EmailIssueCompleted is { } j)
        {
            p.EmailIssueCompleted = j;
        }
    }
}
