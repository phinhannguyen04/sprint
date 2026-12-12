using Devlane.Application.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action quản lý workspace.</summary>
public sealed class WorkspaceErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context) => context.Exception switch
    {
        WorkspaceException { Code: WsError.NotFound or WsError.Forbidden } => Error(404, "Workspace not found"),
        WorkspaceException { Code: WsError.SlugInvalid } => Error(400, "Invalid slug"),
        WorkspaceException { Code: WsError.SlugTaken } => Error(409, "Slug already in use"),
        _ => Error(500, failure),
    };
}
