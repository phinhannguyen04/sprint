using Devlane.Application.Common;
using Devlane.Application.WorkspaceExtras;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action webhook.</summary>
public sealed class WebhookErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            ServiceException<ExError> { Code: ExError.WebhookForbidden } => Error(403, "only workspace admins can manage webhooks"),
            ServiceException<ExError> { Code: ExError.WebhookWorkspace or ExError.WebhookNotFound } => Error(404, "Not found"),
            ServiceException<ExError> { Code: ExError.WebhookBadUrl } => Error(400, "webhook url must be a public http(s) URL"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "WorkspaceExtras", failure);
        }
        return result ?? Error(500, failure);
    }
}
