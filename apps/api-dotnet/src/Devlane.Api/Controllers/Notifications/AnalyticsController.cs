using Devlane.Api.Errors;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.Analytics;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Notifications;
using Devlane.Application.Projects;
using Devlane.Application.Realtime;
using Devlane.Application.Workspaces;
using Devlane.Domain.Notifications;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Notifications;

[ApiController]
[Authorize]
public sealed class AnalyticsController(
    AnalyticsService analyticsService
) : NotificationsAnalyticsControllerBase
{
    /// <summary>API: lấy số liệu phân tích workspace.</summary>
    [HttpGet("api/workspaces/{slug}/analytics/")]
    [AnalyticsErrors("Internal server error")]
    public async Task<IResult> GetWorkspaceAnalytics([FromRoute] string slug) =>
        Results.Ok((await analyticsService.WorkspaceAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());

    /// <summary>API: xuất số liệu workspace ra CSV.</summary>
    [HttpGet("api/workspaces/{slug}/analytics/export/")]
    [AnalyticsErrors("Failed to fetch workspace data")]
    public async Task<IResult> ExportWorkspaceAnalytics([FromRoute] string slug)
    {
        var rows = await analyticsService.ExportWorkspaceAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
        var safe = slug.Replace("\"", "").Replace("\n", "").Replace("\r", "");
        return Csv($"workspace-{safe}-analytics-{DateTime.Now:yyyy-MM-dd}.csv", "Issue ID", rows);
    }

    /// <summary>API: lấy số liệu phân tích project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/analytics/")]
    [AnalyticsErrors("Internal server error")]
    public async Task<IResult> GetProjectAnalytics(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Er(400, "invalid project ID");
        }
        return Results.Ok((await analyticsService.ProjectAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: xuất số liệu project ra CSV.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/analytics/export/")]
    [AnalyticsErrors("Failed to fetch project data")]
    public async Task<IResult> ExportProjectAnalytics(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Er(400, "invalid project ID");
        }
        var rows = await analyticsService.ExportProjectAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Csv($"project-{pid}-analytics-{DateTime.Now:yyyy-MM-dd}.csv", "Project Issue ID", rows);
    }
}
