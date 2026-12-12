using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action thành viên workspace.</summary>
public sealed class MemberErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            WorkspaceException { Code: WsError.NotFound or WsError.Forbidden } => Error(404, "Workspace not found"),
            ExtrasException { Code: ExError.MemberNotFound } => Error(404, "Member not found"),
            ExtrasException { Code: ExError.InvalidRole } => Error(400, "Invalid role"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "WorkspaceExtras", failure);
        }
        return result ?? Error(500, failure);
    }
}
