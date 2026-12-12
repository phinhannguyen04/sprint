using Devlane.Application.Notifications;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action chat.</summary>
public sealed class ChatErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            NotifException { Code: NotifError.ChatForbidden } => Error(404, "Not found"),
            NotifException { Code: NotifError.ChatEmpty } => Error(400, "message is empty"),
            NotifException { Code: NotifError.ChatTooLong } => Error(400, "message is too long"),
            NotifException { Code: NotifError.ChatSelf } => Error(400, "cannot message yourself"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "NotificationsAnalytics", failure);
        }
        return result ?? Error(500, failure);
    }
}
