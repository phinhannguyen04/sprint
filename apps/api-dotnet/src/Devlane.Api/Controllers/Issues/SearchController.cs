using System.Globalization;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Issues;
using Devlane.Api.Errors;
using Devlane.Application.Issues;
using Devlane.Application.Users;
using Devlane.Domain.Issues;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Issues;

[ApiController]
[Authorize]
public sealed class SearchController(
    SearchService searchService,
    RecentVisitService recentVisitService
) : IssuesControllerBase
{
    /// <summary>API: tìm kiếm trong workspace.</summary>
    [HttpGet("api/workspaces/{slug}/search/")]
    [IssueErrors("Search failed")]
    [ErrorResponse(IssueError.Denied, 403, "Forbidden")]
    public async Task<IResult> Search([FromRoute] string slug)
    {
        Guid? pid = null;
        var raw = Request.Query["project_id"].ToString();
        if (raw != "")
        {
            if (!Guid.TryParse(raw, out var g))
            {
                return Err(400, "Invalid project ID");
            }
            pid = g;
        }
        var res = await searchService.SearchAsync(slug, Request.Query["query"].ToString(), pid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.Ok(new { results = res });
    }

    /// <summary>API: liệt kê mục truy cập gần đây.</summary>
    [HttpGet("api/workspaces/{slug}/recent-visits/")]
    [IssueErrors("Failed to list recent visits")]
    [ErrorResponse(IssueError.WorkspaceDenied, 404, "Not found")]
    public async Task<IResult> ListRecentVisits([FromRoute] string slug)
    {
        var limit = 20;
        if (int.TryParse(Request.Query["limit"], out var n) && n > 0 && n <= 100)
        {
            limit = n;
        }
        return Results.Ok(await recentVisitService.ListWithDetailsAsync(slug, HttpContext.Me().Id, limit, HttpContext.RequestAborted));
    }

    /// <summary>API: ghi nhận một lượt truy cập.</summary>
    [HttpPost("api/workspaces/{slug}/recent-visits/")]
    [IssueErrors("Failed to record visit", NotFound = "Not found")]
    [ErrorResponse(IssueError.WorkspaceDenied, 404, "Not found")]
    [ErrorResponse(IssueError.PageNotFound, 404, "Not found")]
    public async Task<IResult> RecordVisit([FromRoute] string slug, [JsonBody] RecordVisitRequest? b)
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.EntityName))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("entity_name"));
        }
        await recentVisitService.RecordVisitAsync(slug, HttpContext.Me().Id, b.EntityName, b.EntityIdentifier, b.ProjectId, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
