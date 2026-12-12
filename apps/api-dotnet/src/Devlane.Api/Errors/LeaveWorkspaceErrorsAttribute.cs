using Devlane.Application.Common;
using Devlane.Application.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi khi rời workspace.</summary>
public sealed class LeaveWorkspaceErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            ServiceException<WsError> { Code: WsError.NotFound } => Error(404, "Workspace not found"),
            ServiceException<WsError> { Code: WsError.Forbidden } => Error(400, "Owner cannot leave"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "WorkspaceExtras", failure);
        }
        return result ?? Error(500, failure);
    }
}
