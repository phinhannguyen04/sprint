using Devlane.Application.Common;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi khi tham gia workspace.</summary>
public sealed class JoinErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            ServiceException<WsError> { Code: WsError.NotFound } => Error(404, "Workspace not found"),
            ServiceException<ExError> { Code: ExError.InviteNotFound } => Error(404, "Invite not found or already accepted"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "WorkspaceExtras", failure);
        }
        return result ?? Error(500, failure);
    }
}
