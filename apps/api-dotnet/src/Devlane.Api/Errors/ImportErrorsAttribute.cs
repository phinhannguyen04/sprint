using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action nhập dữ liệu.</summary>
public sealed class ImportErrorsAttribute : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        if (context.Exception is not ServiceException<ImpError> e)
        {
            Log(context, "Importer", "import failed");
            return Error(500, "Import failed");
        }
        return e.Code switch
        {
            ImpError.Forbidden => Error(403, e.Message),
            ImpError.Workspace or ImpError.NotFound => Error(404, "Not found"),
            _ => Error(400, e.Message),
        };
    }
}
