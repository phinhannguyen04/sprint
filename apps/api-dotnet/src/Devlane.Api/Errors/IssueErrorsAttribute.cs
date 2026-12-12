using Devlane.Api.Common;
using Devlane.Application.Issues;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>
/// Lỗi của các action issue. Mã lỗi không được khai báo sẽ trả về 500 với <c>failure</c>.
/// </summary>
public sealed class IssueErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <summary>Thông báo 404 khi không có quyền hoặc không tìm thấy issue.</summary>
    public string? NotFound { get; set; }

    /// <summary>Trả về 400 khi trạng thái, nhãn, issue cha, người nhận hoặc độ ưu tiên không hợp lệ.</summary>
    public bool ValidatesFields { get; set; }

    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        switch (context.Exception)
        {
            case BadBody b:
                return InvalidBody(b);
            case IssueException e:
                if (Declared(context, e.Code) is { } r)
                {
                    return Error(r.Status, r.Message);
                }
                if (NotFound is not null && e.Code is IssueError.Denied or IssueError.IssueNotFound)
                {
                    return Error(404, NotFound);
                }
                return (ValidatesFields ? FieldError(e.Code) : null) ?? Error(500, failure);
            default:
                Log(context, "Issues", failure);
                return Error(500, failure);
        }
    }

    /// <summary>Phản hồi 400 cho các trường không hợp lệ.</summary>
    private static IResult? FieldError(IssueError code) => code switch
    {
        IssueError.InvalidState => Error(400, "invalid state for project"),
        IssueError.InvalidLabel => Error(400, "invalid label for project"),
        IssueError.InvalidParent => Error(400, "invalid parent for project"),
        IssueError.InvalidAssignee => Error(400, "assignee is not a workspace member"),
        IssueError.InvalidPriority => Error(400, "invalid priority"),
        _ => null,
    };
}
