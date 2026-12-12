namespace Devlane.Application.Email;

/// <summary>Port of Go mail/notification.go. sender: assigned | mentioned | commented | state_changed | subscribed.</summary>
public static class NotificationEmail
{
    /// <summary>Tạo tiêu đề và nội dung email thông báo theo loại sự kiện.</summary>
    public static (string Subject, string Body) Build(string sender, NotificationEmailData d) => (Subject(sender, d), Body(sender, d));

    /// <summary>Tạo tiêu đề email thông báo theo loại sự kiện.</summary>
    private static string Subject(string sender, NotificationEmailData d) => sender switch
    {
        "assigned" => $"{d.ActorName} assigned you to {d.IssueRef}",
        "mentioned" => $"{d.ActorName} mentioned you in {d.IssueRef}",
        "commented" => $"{d.ActorName} commented on {d.IssueRef}",
        "state_changed" => d.OldValue != "" && d.NewValue != ""
            ? $"{d.ActorName} moved {d.IssueRef} from {d.OldValue} to {d.NewValue}"
            : $"{d.ActorName} changed the state of {d.IssueRef}",
        "subscribed" => d.FieldName != ""
            ? $"{d.ActorName} updated {d.FieldName} on {d.IssueRef}"
            : $"{d.ActorName} updated {d.IssueRef}",
        _ => $"Update on {d.IssueRef}",
    };

    /// <summary>Tạo nội dung email thông báo kèm đường dẫn tới issue.</summary>
    private static string Body(string sender, NotificationEmailData d)
    {
        var greeting = $"Hi {d.ReceiverName},\n\n";
        var footer = $"\n\nView issue: {d.IssueUrl}\n\nWorkspace: {d.WorkspaceName}\n\n---\nYou're receiving this because you're watching this issue.";
        string FromTo(string msg) =>
            d.OldValue != "" && d.NewValue != "" ? msg + $"\nFrom: {d.OldValue}\nTo: {d.NewValue}"
            : d.NewValue != "" ? msg + $"\nTo: {d.NewValue}" : msg;
        switch (sender)
        {
            case "assigned":
                return greeting + $"{d.ActorName} assigned you to {d.IssueRef}: {d.IssueTitle}" + footer;
            case "mentioned":
                return greeting + $"{d.ActorName} mentioned you in {d.IssueRef}: {d.IssueTitle}" + footer;
            case "commented":
                var m = $"{d.ActorName} commented on {d.IssueRef}: {d.IssueTitle}";
                if (d.CommentPreview != "")
                {
                    m += $"\n\nComment preview:\n{d.CommentPreview}";
                }
                return greeting + m + footer;
            case "state_changed":
                return greeting + FromTo($"{d.ActorName} changed the state of {d.IssueRef}: {d.IssueTitle}") + footer;
            case "subscribed":
                var s = d.FieldName != ""
                    ? $"{d.ActorName} updated {d.FieldName} on {d.IssueRef}: {d.IssueTitle}"
                    : $"{d.ActorName} updated {d.IssueRef}: {d.IssueTitle}";
                return greeting + FromTo(s) + footer;
            default:
                return greeting + $"{d.ActorName} updated {d.IssueRef}: {d.IssueTitle}" + footer;
        }
    }
}
