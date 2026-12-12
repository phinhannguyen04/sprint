using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.EpicsEstimates;
using Devlane.Application.Projects;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action epic, estimate, intake và planning poker.</summary>
public sealed class EpicEstimateErrorsAttribute(string failure) : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        switch (context.Exception)
        {
            case BadBody b:
                return InvalidBody(b);
            case EeException e:
                return Error(e.Status, e.Message);
            case ServiceException<ProjectError>:
                return Error(404, "Not found");
            default:
                Log(context, "EpicsEstimates", failure);
                return Error(500, failure);
        }
    }
}
