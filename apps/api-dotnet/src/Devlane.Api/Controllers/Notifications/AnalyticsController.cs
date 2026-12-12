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
    public Task<IResult> GetWorkspaceAnalytics([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        Results.Ok((await analyticsService.WorkspaceAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Internal server error", e => AnalyticsMap(e, false));

    /// <summary>API: xuất số liệu workspace ra CSV.</summary>
    [HttpGet("api/workspaces/{slug}/analytics/export/")]
    public Task<IResult> ExportWorkspaceAnalytics([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        {
            var rows = await analyticsService.ExportWorkspaceAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
            var safe = slug.Replace("\"", "").Replace("\n", "").Replace("\r", "");
            return Csv($"workspace-{safe}-analytics-{DateTime.Now:yyyy-MM-dd}.csv", "Issue ID", rows);
        }, "Failed to fetch workspace data", e => AnalyticsMap(e, false));

    /// <summary>API: lấy số liệu phân tích project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/analytics/")]
    public Task<IResult> GetProjectAnalytics(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Er(400, "invalid project ID"));
        }
        return Run(HttpContext, async () => Results.Ok((await analyticsService.ProjectAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()),
            "Internal server error", e => AnalyticsMap(e, true));
    }

    /// <summary>API: xuất số liệu project ra CSV.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/analytics/export/")]
    public Task<IResult> ExportProjectAnalytics(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Er(400, "invalid project ID"));
        }
        return Run(HttpContext, async () =>
        {
            var rows = await analyticsService.ExportProjectAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Csv($"project-{pid}-analytics-{DateTime.Now:yyyy-MM-dd}.csv", "Project Issue ID", rows);
        }, "Failed to fetch project data", e => AnalyticsMap(e, true));
    }
}
