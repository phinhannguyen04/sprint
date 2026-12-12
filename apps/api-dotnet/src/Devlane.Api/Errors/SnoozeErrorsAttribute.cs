using Devlane.Application.Common;
using Devlane.Application.Notifications;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi khi tạm ẩn thông báo.</summary>
public sealed class SnoozeErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            ServiceException<NotifError> { Code: NotifError.Forbidden } => Error(404, "Not found"),
            ServiceException<NotifError> { Code: NotifError.InvalidSnooze } => Error(400, "Snooze time must be in the future"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "NotificationsAnalytics", failure);
        }
        return result ?? Error(500, failure);
    }
}
