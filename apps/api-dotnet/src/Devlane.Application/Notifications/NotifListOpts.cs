namespace Devlane.Application.Notifications;

public sealed class NotifListOpts
{
    public bool UnreadOnly, MentionsOnly, IncludeArchived, IncludeSnoozed;
    public bool? Archived;
}
