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
[AllowAnonymous]
public sealed class HealthController(
    IDatabaseHealth databaseHealth
) : NotificationsAnalyticsControllerBase
{
    /// <summary>API: kiểm tra tiến trình còn hoạt động.</summary>
    [HttpGet("health")]
    public IResult GetHealth() =>
        Results.Json(new { status = "ok" });

    /// <summary>API: kiểm tra hệ thống sẵn sàng (kết nối database).</summary>
    [HttpGet("ready")]
    public async Task<IResult> GetReady()
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            await databaseHealth.PingAsync(cts.Token);
            return Results.Json(new { status = "ready" });
        }
        catch (Exception)
        {
            return Results.Json(new { status = "not_ready" }, statusCode: 503);
        }
    }
}
