using Devlane.Application.Common;
using Devlane.Application.Notifications;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action thông báo.</summary>
public sealed class NotificationErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            ServiceException<NotifError> { Code: NotifError.Forbidden } => Error(404, "Not found"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "NotificationsAnalytics", failure);
        }
        return result ?? Error(500, failure);
    }
}
