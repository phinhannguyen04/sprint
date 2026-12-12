using Devlane.Application.Common;
using Devlane.Domain.Users;

namespace Devlane.Application.Users;

/// <summary>Chuyển entity của Users thành dữ liệu trả về.</summary>
public static class UsersResponseMappings
{
    /// <summary>Dữ liệu trả về của tuỳ chọn thông báo chung.</summary>
    public static NotificationPreferenceResponse ToResponse(this NotificationPreference e) => new()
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
}
