using Devlane.Api.Common;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>
/// Lớp cơ sở cho việc chuyển ngoại lệ của một action thành phản hồi {"error": "..."}.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public abstract class ApiErrorsAttribute : ExceptionFilterAttribute
{
    /// <inheritdoc />
    public sealed override void OnException(ExceptionContext context)
    {
        if (context.Exception is OperationCanceledException)
        {
            return;
        }
        context.Result = new HttpResultAdapter(Map(context));
        context.ExceptionHandled = true;
    }

    /// <summary>Chọn phản hồi tương ứng với ngoại lệ.</summary>
    protected abstract IResult Map(ExceptionContext context);

    /// <summary>Tạo phản hồi lỗi.</summary>
    protected static IResult Error(int status, string message) => ApiResults.Err(status, message);

    /// <summary>Tạo phản hồi 400 cho body không hợp lệ, kèm chi tiết.</summary>
    protected static IResult InvalidBody(BadBody body) => Results.Json(new { error = body.Message, detail = body.Detail }, statusCode: 400);

    /// <summary>Ghi log ngoại lệ không lường trước.</summary>
    protected static void Log(ExceptionContext context, string category, string message) =>
        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(category)
            .LogError(context.Exception, "{Message}", message);

    /// <summary>Đọc các khai báo <see cref="ErrorResponseAttribute"/> của action.</summary>
    protected static ErrorResponseAttribute? Declared(ExceptionContext context, Enum code) =>
        context.ActionDescriptor.EndpointMetadata.OfType<ErrorResponseAttribute>().FirstOrDefault(r => r.Code.Equals(code));
}
