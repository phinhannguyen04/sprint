using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.CyclesModules;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action cycle và module.</summary>
public sealed class CycleModuleErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <summary>Thông báo khi khoảng ngày không hợp lệ.</summary>
    public string InvalidDates { get; set; } = "start date must be on or before the end date";

    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        switch (context.Exception)
        {
            case BadBody b:
                return b.Detail is null ? Error(400, b.Message) : InvalidBody(b);
            case ServiceException<CmError> e:
                return e.Code switch
                {
                    CmError.NotFound => Error(404, "Not found"),
                    CmError.InvalidDates => Error(400, InvalidDates),
                    CmError.InvalidTarget => Error(400, "Invalid target cycle"),
                    _ => Error(500, failure),
                };
            default:
                Log(context, "CyclesModules", failure);
                return Error(500, failure);
        }
    }
}
