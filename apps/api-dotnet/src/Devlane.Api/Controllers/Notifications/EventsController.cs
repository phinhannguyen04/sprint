using System.Globalization;
using System.Text;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.Analytics;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Notifications;
using Devlane.Application.Projects;
using Devlane.Application.Realtime;
using Devlane.Application.Users;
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
public sealed class EventsController(
    IRealtimeHub realtimeHub
) : NotificationsAnalyticsControllerBase
{
    /// <summary>API: mở luồng Server-Sent Events nhận sự kiện realtime.</summary>
    [HttpGet("api/events/")]
    public async Task Stream()
    {
        var h = Response.Headers;
        h.ContentType = "text/event-stream";
        h.CacheControl = "no-cache";
        h["X-Accel-Buffering"] = "no";
        using var sub = realtimeHub.Subscribe(HttpContext.Me().Id);
        var ct = HttpContext.RequestAborted;
        async Task<bool> Write(string s)
        {
            try
            {
                await Response.WriteAsync(s, ct);
                await Response.Body.FlushAsync(ct);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
        if (!await Write("retry: 3000\n: connected\n\n"))
        {
            return;
        }
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));
        var read = sub.Reader.WaitToReadAsync(ct).AsTask();
        var tick = timer.WaitForNextTickAsync(ct).AsTask();
        while (!ct.IsCancellationRequested)
        {
            Task done;
            try
            {
                done = await Task.WhenAny(read, tick);
            }
            catch (Exception)
            {
                return;
            }
            if (done == read)
            {
                bool more;
                try
                {
                    more = await read;
                }
                catch (Exception)
                {
                    return;
                }
                if (!more)
                {
                    return;
                }
                while (sub.Reader.TryRead(out var e))
                {
                    if (!await Write("event: " + e.Type + "\ndata: " + JsonSerializer.Serialize(e) + "\n\n"))
                    {
                        return;
                    }
                }
                read = sub.Reader.WaitToReadAsync(ct).AsTask();
            }
            else
            {
                bool ok;
                try
                {
                    ok = await tick;
                }
                catch (Exception)
                {
                    return;
                }
                if (!ok || !await Write(": ping\n\n"))
                {
                    return;
                }
                tick = timer.WaitForNextTickAsync(ct).AsTask();
            }
        }
    }
}
