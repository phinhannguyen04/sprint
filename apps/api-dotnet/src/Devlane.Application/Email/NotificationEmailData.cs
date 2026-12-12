namespace Devlane.Application.Email;

public sealed class NotificationEmailData
{
    public string ReceiverName { get; set; } = "";
    public string ActorName { get; set; } = "";
    public string IssueRef { get; set; } = "";
    public string IssueTitle { get; set; } = "";
    public string IssueUrl { get; set; } = "";
    public string WorkspaceName { get; set; } = "";
    public string CommentPreview { get; set; } = "";
    public string FieldName { get; set; } = "";
    public string OldValue { get; set; } = "";
    public string NewValue { get; set; } = "";
}
