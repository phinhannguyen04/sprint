using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Errors;

/// <summary>Lỗi của các action tích hợp GitHub và Slack.</summary>
public sealed class IntegrationErrorsAttribute : ApiErrorsAttribute
{
    /// <inheritdoc />
    protected override IResult Map(ExceptionContext context)
    {
        if (context.Exception is not ServiceException<IntError> e)
        {
            Log(context, "Integrations", "integration request failed");
            return Results.Json(new { error = "Integration request failed", detail = "internal error" }, statusCode: 500);
        }
        return e.Code switch
        {
            IntError.NotFound or IntError.RepoSyncNotFound or IntError.IssueLinkNotFound => Error(404, "Not found"),
            IntError.AlreadyInstalled or IntError.RepoSyncExists => Error(409, e.Message),
            IntError.InvalidPrUrl or IntError.PrRepoMismatch or IntError.BadRequest => Error(400, e.Message),
            IntError.AppNotConfigured => Error(503, e.Message),
            IntError.InstallationFetch => Error(502, e.Message),
            IntError.Workspace or IntError.Project => Error(404, "Workspace or project not found"),
            _ => Results.Json(new { error = "Integration request failed", detail = e.Message }, statusCode: 500),
        };
    }
}
