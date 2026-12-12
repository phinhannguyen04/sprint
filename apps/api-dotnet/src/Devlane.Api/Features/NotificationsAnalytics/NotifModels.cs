using System.Text.Json.Nodes;

namespace Devlane.Api.Features.NotificationsAnalytics;

public static class Utc
{
    public static DateTime? Of(DateTime? v) => v is null ? null : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc);
    public static DateTime Of(DateTime v) => DateTime.SpecifyKind(v, DateTimeKind.Utc);
}

public sealed class Notification
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string? Message { get; set; }          // JSON text
    public string? Sender { get; set; }
    public Guid ReceiverId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? TriggeredById { get; set; }
    public Guid? EntityIdentifier { get; set; }
    public string? EntityName { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? SnoozedTill { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Go JSON shape (omitempty fields dropped when null/empty).</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id.ToString(), ["title"] = Title };
        if (!string.IsNullOrEmpty(Message)) { try { d["message"] = JsonNode.Parse(Message); } catch { /* skip malformed */ } }
        if (!string.IsNullOrEmpty(Sender)) d["sender"] = Sender;
        d["receiver_id"] = ReceiverId.ToString();
        d["workspace_id"] = WorkspaceId.ToString();
        if (ProjectId is not null) d["project_id"] = ProjectId.Value.ToString();
        if (TriggeredById is not null) d["triggered_by_id"] = TriggeredById.Value.ToString();
        if (EntityIdentifier is not null) d["entity_identifier"] = EntityIdentifier.Value.ToString();
        if (!string.IsNullOrEmpty(EntityName)) d["entity_name"] = EntityName;
        if (ReadAt is not null) d["read_at"] = Utc.Of(ReadAt);
        if (SnoozedTill is not null) d["snoozed_till"] = Utc.Of(SnoozedTill);
        if (ArchivedAt is not null) d["archived_at"] = Utc.Of(ArchivedAt);
        d["created_at"] = Utc.Of(CreatedAt);
        d["updated_at"] = Utc.Of(UpdatedAt);
        return d;
    }
}

public static class NotifSender
{
    public const string Assigned = "assigned", Mentioned = "mentioned", Commented = "commented", StateChanged = "state_changed",
        Subscribed = "subscribed", Created = "created", Poker = "poker";
}

public sealed class NotifListOpts
{
    public bool UnreadOnly, MentionsOnly, IncludeArchived, IncludeSnoozed;
    public bool? Archived;
}

public sealed class DirectMessage
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid SenderId { get; set; }
    public Guid ReceiverId { get; set; }
    public string Body { get; set; } = "";
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id.ToString(), ["workspace_id"] = WorkspaceId.ToString(), ["sender_id"] = SenderId.ToString(),
            ["receiver_id"] = ReceiverId.ToString(), ["body"] = Body,
        };
        if (ReadAt is not null) d["read_at"] = Utc.Of(ReadAt);
        d["created_at"] = Utc.Of(CreatedAt);
        d["updated_at"] = Utc.Of(UpdatedAt);
        return d;
    }
}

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

    public object ToJson() => new Dictionary<string, object?>
    {
        ["property_change"] = PropertyChange, ["state_change"] = StateChange, ["comment"] = CommentEnabled, ["mention"] = Mention,
        ["issue_completed"] = IssueCompleted, ["email_property_change"] = EmailPropertyChange, ["email_state_change"] = EmailStateChange,
        ["email_comment"] = EmailComment, ["email_mention"] = EmailMention, ["email_issue_completed"] = EmailIssueCompleted,
    };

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

public sealed record NotifPrefBody(bool? PropertyChange, bool? StateChange, bool? Comment, bool? Mention, bool? IssueCompleted,
    bool? EmailPropertyChange, bool? EmailStateChange, bool? EmailComment, bool? EmailMention, bool? EmailIssueCompleted)
{
    public void ApplyTo(NotifPref p)
    {
        if (PropertyChange is { } a) p.PropertyChange = a;
        if (StateChange is { } b) p.StateChange = b;
        if (Comment is { } c) p.CommentEnabled = c;
        if (Mention is { } d) p.Mention = d;
        if (IssueCompleted is { } e) p.IssueCompleted = e;
        if (EmailPropertyChange is { } f) p.EmailPropertyChange = f;
        if (EmailStateChange is { } g) p.EmailStateChange = g;
        if (EmailComment is { } h) p.EmailComment = h;
        if (EmailMention is { } i) p.EmailMention = i;
        if (EmailIssueCompleted is { } j) p.EmailIssueCompleted = j;
    }
}
