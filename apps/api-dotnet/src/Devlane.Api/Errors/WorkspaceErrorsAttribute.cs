using Devlane.Application.Common;
using Devlane.Application.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action quản lý workspace.</summary>
public sealed class WorkspaceErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context) => context.Exception switch
    {
        ServiceException<WsError> { Code: WsError.NotFound or WsError.Forbidden } => Error(404, "Workspace not found"),
        ServiceException<WsError> { Code: WsError.SlugInvalid } => Error(400, "Invalid slug"),
        ServiceException<WsError> { Code: WsError.SlugTaken } => Error(409, "Slug already in use"),
        _ => Error(500, failure),
    };
}
