using Devlane.Application.Common;
using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Chuyển entity của Notifications thành dữ liệu trả về.</summary>
public static class NotificationsResponseMappings
{
    /// <summary>Dữ liệu trả về của tin nhắn trực tiếp.</summary>
    public static DirectMessageResponse ToResponse(this DirectMessage e) => new()
    {
        Id = e.Id.ToString(),
        WorkspaceId = e.WorkspaceId.ToString(),
        SenderId = e.SenderId.ToString(),
        ReceiverId = e.ReceiverId.ToString(),
        Body = e.Body,
        ReadAt = ResponseValues.Utc(e.ReadAt),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };

    /// <summary>Dữ liệu trả về của tuỳ chọn thông báo theo phạm vi.</summary>
    public static NotifPrefResponse ToResponse(this NotifPref e) => new()
    {
        PropertyChange = e.PropertyChange,
        StateChange = e.StateChange,
        Comment = e.CommentEnabled,
        Mention = e.Mention,
        IssueCompleted = e.IssueCompleted,
        EmailPropertyChange = e.EmailPropertyChange,
        EmailStateChange = e.EmailStateChange,
        EmailComment = e.EmailComment,
        EmailMention = e.EmailMention,
        EmailIssueCompleted = e.EmailIssueCompleted,
    };

    /// <summary>Dữ liệu trả về của thông báo.</summary>
    public static NotificationResponse ToResponse(this Notification e) => new()
    {
        Id = e.Id.ToString(),
        Title = e.Title,
        Message = ResponseValues.Json(e.Message),
        Sender = ResponseValues.Text(e.Sender),
        ReceiverId = e.ReceiverId.ToString(),
        WorkspaceId = e.WorkspaceId.ToString(),
        ProjectId = e.ProjectId?.ToString(),
        TriggeredById = e.TriggeredById?.ToString(),
        EntityIdentifier = e.EntityIdentifier?.ToString(),
        EntityName = ResponseValues.Text(e.EntityName),
        ReadAt = ResponseValues.Utc(e.ReadAt),
        SnoozedTill = ResponseValues.Utc(e.SnoozedTill),
        ArchivedAt = ResponseValues.Utc(e.ArchivedAt),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };
}
