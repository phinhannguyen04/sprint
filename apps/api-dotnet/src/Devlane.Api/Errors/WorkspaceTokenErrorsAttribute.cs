using Devlane.Application.Common;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action API token của workspace.</summary>
public sealed class WorkspaceTokenErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            ServiceException<WsError> { Code: WsError.NotFound } => Error(404, "Workspace not found"),
            ServiceException<WsError> { Code: WsError.Forbidden } => Error(403, "Admin access required"),
            ServiceException<ExError> { Code: ExError.TokenNotFound } => Error(404, "Token not found"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "WorkspaceExtras", failure);
        }
        return result ?? Error(500, failure);
    }
}
