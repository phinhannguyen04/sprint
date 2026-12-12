using System.Globalization;
using System.Text;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Notifications;
using Devlane.Api.Errors;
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
public sealed class NotificationsController(
    NotificationService notificationService,
    WorkspaceService workspaceService,
    INotifPrefStore notifPrefStore,
    ProjectService projectService
) : NotificationsAnalyticsControllerBase
{
    /// <summary>API: liệt kê thông báo.</summary>
    [HttpGet("api/workspaces/{slug}/notifications/")]
    [NotificationErrors("Failed to list notifications")]
    public async Task<IResult> ListNotifications([FromRoute] string slug)
    {
        var q = Request.Query;
        var o = new NotifListOpts { UnreadOnly = q["unread_only"] == "true", MentionsOnly = q["mentions"] == "true" };
        switch ((string?)q["archived"])
        {
            case "true":
                o.Archived = true;
                o.IncludeSnoozed = true;
                break;
            case "all":
                o.IncludeArchived = true;
                o.IncludeSnoozed = true;
                break;
        }
        return Results.Ok((await notificationService.ListAsync(slug, HttpContext.Me().Id, o, HttpContext.RequestAborted)).Select(n => n.ToResponse()));
    }

    /// <summary>API: đếm thông báo chưa đọc.</summary>
    [HttpGet("api/workspaces/{slug}/notifications/unread-count/")]
    [NotificationErrors("Failed to count notifications")]
    public async Task<IResult> GetUnreadCount([FromRoute] string slug)
    {
        var (t, m) = await notificationService.UnreadCountAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.Ok(new { total = t, mentions = m });
    }

    /// <summary>API: đánh dấu đã đọc tất cả thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/mark-all-read/")]
    [NotificationErrors("Failed to mark all read")]
    public async Task<IResult> MarkAllRead([FromRoute] string slug)
    {
        await notificationService.MarkAllReadAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: đánh dấu thông báo đã đọc.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/read/")]
    [NotificationErrors("Failed to mark read")]
    public async Task<IResult> MarkRead([RouteGuid("Invalid notification ID")] Guid id)
    {
        await notificationService.MarkReadAsync(id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: đánh dấu thông báo chưa đọc.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/read/")]
    [NotificationErrors("Failed to mark unread")]
    public async Task<IResult> MarkUnread([RouteGuid("Invalid notification ID")] Guid id)
    {
        await notificationService.MarkUnreadAsync(id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lưu trữ thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/archive/")]
    [NotificationErrors("Failed to archive")]
    public async Task<IResult> Archive([RouteGuid("Invalid notification ID")] Guid id)
    {
        await notificationService.ArchiveAsync(id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: bỏ lưu trữ thông báo.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/archive/")]
    [NotificationErrors("Failed to unarchive")]
    public async Task<IResult> Unarchive([RouteGuid("Invalid notification ID")] Guid id)
    {
        await notificationService.UnarchiveAsync(id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: bỏ tạm ẩn thông báo.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/snooze/")]
    [NotificationErrors("Failed to unsnooze")]
    public async Task<IResult> Unsnooze([RouteGuid("Invalid notification ID")] Guid id)
    {
        await notificationService.UnsnoozeAsync(id, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: tạm ẩn thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/snooze/")]
    [SnoozeErrors("Failed to snooze")]
    public async Task<IResult> Snooze([RouteGuid("Invalid notification ID")] Guid id, [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] SnoozeNotificationRequest? b)
    {
        if (b?.Until is not { } until || until.Year <= 1)
        {
            return Err(400, "Invalid request");
        }

        await notificationService.SnoozeAsync(id, HttpContext.Me().Id, until.UtcDateTime, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lấy tuỳ chọn thông báo của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/notification-preferences/")]
    [WorkspacePreferenceErrors("Failed to load preferences")]
    public async Task<IResult> GetWorkspacePreferences([FromRoute] string slug)
    {
        var wsId = await WorkspaceForMember(workspaceService, slug, HttpContext);
        return Results.Ok((await notifPrefStore.ResolveAsync(HttpContext.Me().Id, wsId, null, HttpContext.RequestAborted) ?? new NotifPref()).ToResponse());
    }

    /// <summary>API: cập nhật tuỳ chọn thông báo của workspace.</summary>
    [HttpPut("api/workspaces/{slug}/notification-preferences/")]
    [WorkspacePreferenceErrors("Failed to save preferences")]
    public async Task<IResult> UpdateWorkspacePreferences([FromRoute] string slug, [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] NotifPrefBody? body)
    {
        var wsId = await WorkspaceForMember(workspaceService, slug, HttpContext);
        if (body is null)
        {
            return Invalid("invalid body");
        }
        var me = HttpContext.Me().Id;
        var pref = await notifPrefStore.ResolveAsync(me, wsId, null, HttpContext.RequestAborted) ?? new NotifPref();
        body.ApplyTo(pref);
        await notifPrefStore.UpsertScopedAsync(me, wsId, null, pref, HttpContext.RequestAborted);
        return Results.Ok(pref.ToResponse());
    }

    /// <summary>API: lấy tuỳ chọn thông báo của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/notification-preferences/")]
    [ProjectPreferenceErrors("Failed to load preferences")]
    public async Task<IResult> GetProjectPreferences(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId
    )
    {
        var a = await projectService.GetWithRoleAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.Ok((await notifPrefStore.ResolveAsync(HttpContext.Me().Id, a.Workspace.Id, projectId, HttpContext.RequestAborted) ?? new NotifPref()).ToResponse());
    }

    /// <summary>API: cập nhật tuỳ chọn thông báo của project.</summary>
    [HttpPut("api/workspaces/{slug}/projects/{projectId}/notification-preferences/")]
    [ProjectPreferenceErrors("Failed to save preferences")]
    public async Task<IResult> UpdateProjectPreferences(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] NotifPrefBody? body
    )
    {
        var me = HttpContext.Me().Id;
        var a = await projectService.GetWithRoleAsync(slug, projectId, me, HttpContext.RequestAborted);
        if (body is null)
        {
            return Invalid("invalid body");
        }
        var pref = await notifPrefStore.ResolveAsync(me, a.Workspace.Id, projectId, HttpContext.RequestAborted) ?? new NotifPref();
        body.ApplyTo(pref);
        await notifPrefStore.UpsertScopedAsync(me, a.Workspace.Id, projectId, pref, HttpContext.RequestAborted);
        return Results.Ok(pref.ToResponse());
    }
}
