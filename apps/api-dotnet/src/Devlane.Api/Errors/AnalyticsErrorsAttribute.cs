using Devlane.Application.Common;
using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action phân tích.</summary>
public sealed class AnalyticsErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var result = context.Exception switch
        {
            ServiceException<WsError> { Code: WsError.Forbidden } => Error(403, "Forbidden"),
            ServiceException<WsError> { Code: WsError.NotFound } => Error(404, "Workspace not found"),
            ServiceException<ProjectError> { Code: ProjectError.Forbidden } => Error(403, "Forbidden"),
            ServiceException<ProjectError> { Code: ProjectError.NotFound } => Error(404, "Project not found"),
            _ => null,
        };
        if (result is null)
        {
            Log(context, "NotificationsAnalytics", failure);
        }
        return result ?? Error(500, failure);
    }
}
