using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi không có ánh xạ riêng: luôn trả về 500.</summary>
public sealed class ExtrasErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        Log(context, "WorkspaceExtras", failure);
        return Error(500, failure);
    }
}
