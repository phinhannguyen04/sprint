using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.ViewsPages;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action view, page, sticky và liên kết nhanh.</summary>
public sealed class ViewPageErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <summary>Trả về 404 thay vì 500 khi không tìm thấy project.</summary>
    public bool ProjectNotFoundAs404 { get; set; }

    /// <summary>Thông báo 500 riêng cho request DELETE, khi một action phục vụ cả POST và DELETE.</summary>
    public string? DeleteFailure { get; set; }

    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        var message = DeleteFailure is not null && HttpMethods.IsDelete(context.HttpContext.Request.Method) ? DeleteFailure : failure;
        switch (context.Exception)
        {
            case BadBody b:
                return InvalidBody(b);
            case ServiceException<VpError> e:
                return e.Code switch
                {
                    VpError.Forbidden or VpError.ViewNotFound or VpError.PageNotFound => Error(404, "Not found"),
                    VpError.ProjectNotFound when ProjectNotFoundAs404 => Error(404, "Not found"),
                    VpError.PageReadOnly => Error(403, "No permission to edit this page"),
                    VpError.PageLocked => Error(409, "Page is locked"),
                    VpError.PageArchived => Error(409, "Page is archived"),
                    VpError.PageNotArchived => Error(409, "Page must be archived before deletion"),
                    VpError.PageBadParent => Error(400, "Invalid parent page"),
                    VpError.PageBadRequest => Error(400, "Invalid request"),
                    VpError.PageSameProject => Error(400, "Page is already in that project"),
                    VpError.PageMoveConflict => Error(409, "The page changed while moving. Try again."),
                    _ => Error(500, message),
                };
            default:
                Log(context, "ViewsPages", message);
                return Error(500, message);
        }
    }
}
