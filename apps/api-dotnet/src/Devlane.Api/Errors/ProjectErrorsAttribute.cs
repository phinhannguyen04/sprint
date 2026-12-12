using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.Projects;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>
/// Lỗi của các action project. Mã lỗi không được khai báo sẽ trả về 500 với <c>failure</c>.
/// </summary>
public sealed class ProjectErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <summary>Thông báo 404 khi không có quyền hoặc không tìm thấy.</summary>
    public string? NotFound { get; set; }

    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        switch (context.Exception)
        {
            case BadBody b:
                return InvalidBody(b);
            case ServiceException<ProjectError> e:
                if (Declared(context, e.Code) is { } r)
                {
                    return Error(r.Status, r.Message);
                }
                if (NotFound is not null && e.Code is ProjectError.NotFound or ProjectError.Forbidden)
                {
                    return Error(404, NotFound);
                }
                return Error(500, failure);
            default:
                Log(context, "Projects", failure);
                return Error(500, failure);
        }
    }
}
