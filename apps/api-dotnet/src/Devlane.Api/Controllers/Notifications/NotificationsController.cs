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
        return Results.Ok((await notificationService.ListAsync(slug, HttpContext.Me().Id, o, HttpContext.RequestAborted)).Select(n => n.ToJson()));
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
    public Task<IResult> MarkRead([FromRoute] string id) =>
        Op(HttpContext, id, (nid, uid, t) => notificationService.MarkReadAsync(nid, uid, t));

    /// <summary>API: đánh dấu thông báo chưa đọc.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/read/")]
    [NotificationErrors("Failed to mark unread")]
    public Task<IResult> MarkUnread([FromRoute] string id) =>
        Op(HttpContext, id, (nid, uid, t) => notificationService.MarkUnreadAsync(nid, uid, t));

    /// <summary>API: lưu trữ thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/archive/")]
    [NotificationErrors("Failed to archive")]
    public Task<IResult> Archive([FromRoute] string id) =>
        Op(HttpContext, id, (nid, uid, t) => notificationService.ArchiveAsync(nid, uid, t));

    /// <summary>API: bỏ lưu trữ thông báo.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/archive/")]
    [NotificationErrors("Failed to unarchive")]
    public Task<IResult> Unarchive([FromRoute] string id) =>
        Op(HttpContext, id, (nid, uid, t) => notificationService.UnarchiveAsync(nid, uid, t));

    /// <summary>API: bỏ tạm ẩn thông báo.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/snooze/")]
    [NotificationErrors("Failed to unsnooze")]
    public Task<IResult> Unsnooze([FromRoute] string id) =>
        Op(HttpContext, id, (nid, uid, t) => notificationService.UnsnoozeAsync(nid, uid, t));

    /// <summary>API: tạm ẩn thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/snooze/")]
    [SnoozeErrors("Failed to snooze")]
    public async Task<IResult> Snooze([FromRoute] string id)
    {
        if (!Guid.TryParse(id, out var nid))
        {
            return Er(400, "Invalid notification ID");
        }
        var b = await Body<SnoozeBody>(HttpContext);
        if (b?.Until is not { } until || until.Year <= 1)
        {
            return Er(400, "Invalid request");
        }

        await notificationService.SnoozeAsync(nid, HttpContext.Me().Id, until.UtcDateTime, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lấy tuỳ chọn thông báo của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/notification-preferences/")]
    [WorkspacePreferenceErrors("Failed to load preferences")]
    public async Task<IResult> GetWorkspacePreferences([FromRoute] string slug)
    {
        var wsId = await WorkspaceForMember(workspaceService, slug, HttpContext);
        return Results.Ok((await notifPrefStore.ResolveAsync(HttpContext.Me().Id, wsId, null, HttpContext.RequestAborted) ?? new NotifPref()).ToJson());
    }

    /// <summary>API: cập nhật tuỳ chọn thông báo của workspace.</summary>
    [HttpPut("api/workspaces/{slug}/notification-preferences/")]
    [WorkspacePreferenceErrors("Failed to save preferences")]
    public async Task<IResult> UpdateWorkspacePreferences([FromRoute] string slug)
    {
        var wsId = await WorkspaceForMember(workspaceService, slug, HttpContext);
        var body = await Body<NotifPrefBody>(HttpContext);
        if (body is null)
        {
            return Invalid("invalid body");
        }
        var me = HttpContext.Me().Id;
        var pref = await notifPrefStore.ResolveAsync(me, wsId, null, HttpContext.RequestAborted) ?? new NotifPref();
        body.ApplyTo(pref);
        await notifPrefStore.UpsertScopedAsync(me, wsId, null, pref, HttpContext.RequestAborted);
        return Results.Ok(pref.ToJson());
    }

    /// <summary>API: lấy tuỳ chọn thông báo của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/notification-preferences/")]
    [ProjectPreferenceErrors("Failed to load preferences")]
    public async Task<IResult> GetProjectPreferences(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Er(400, "Invalid project ID");
        }
        var a = await projectService.GetWithRoleAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.Ok((await notifPrefStore.ResolveAsync(HttpContext.Me().Id, a.Workspace.Id, pid, HttpContext.RequestAborted) ?? new NotifPref()).ToJson());
    }

    /// <summary>API: cập nhật tuỳ chọn thông báo của project.</summary>
    [HttpPut("api/workspaces/{slug}/projects/{projectId}/notification-preferences/")]
    [ProjectPreferenceErrors("Failed to save preferences")]
    public async Task<IResult> UpdateProjectPreferences(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Er(400, "Invalid project ID");
        }
        var me = HttpContext.Me().Id;
        var a = await projectService.GetWithRoleAsync(slug, pid, me, HttpContext.RequestAborted);
        var body = await Body<NotifPrefBody>(HttpContext);
        if (body is null)
        {
            return Invalid("invalid body");
        }
        var pref = await notifPrefStore.ResolveAsync(me, a.Workspace.Id, pid, HttpContext.RequestAborted) ?? new NotifPref();
        body.ApplyTo(pref);
        await notifPrefStore.UpsertScopedAsync(me, a.Workspace.Id, pid, pref, HttpContext.RequestAborted);
        return Results.Ok(pref.ToJson());
    }
}
