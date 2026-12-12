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
    public Task<IResult> ListNotifications([FromRoute] string slug) =>
        Run(HttpContext, async () =>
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
        }, "Failed to list notifications", Notif404);

    /// <summary>API: đếm thông báo chưa đọc.</summary>
    [HttpGet("api/workspaces/{slug}/notifications/unread-count/")]
    public Task<IResult> GetUnreadCount([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        {
            var (t, m) = await notificationService.UnreadCountAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.Ok(new { total = t, mentions = m });
        }, "Failed to count notifications", Notif404);

    /// <summary>API: đánh dấu đã đọc tất cả thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/mark-all-read/")]
    public Task<IResult> MarkAllRead([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        {
            await notificationService.MarkAllReadAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to mark all read", Notif404);

    /// <summary>API: đánh dấu thông báo đã đọc.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/read/")]
    public Task<IResult> MarkRead([FromRoute] string id) =>
        Op(HttpContext, id, "Failed to mark read", (nid, uid, t) => notificationService.MarkReadAsync(nid, uid, t));

    /// <summary>API: đánh dấu thông báo chưa đọc.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/read/")]
    public Task<IResult> MarkUnread([FromRoute] string id) =>
        Op(HttpContext, id, "Failed to mark unread", (nid, uid, t) => notificationService.MarkUnreadAsync(nid, uid, t));

    /// <summary>API: lưu trữ thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/archive/")]
    public Task<IResult> Archive([FromRoute] string id) =>
        Op(HttpContext, id, "Failed to archive", (nid, uid, t) => notificationService.ArchiveAsync(nid, uid, t));

    /// <summary>API: bỏ lưu trữ thông báo.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/archive/")]
    public Task<IResult> Unarchive([FromRoute] string id) =>
        Op(HttpContext, id, "Failed to unarchive", (nid, uid, t) => notificationService.UnarchiveAsync(nid, uid, t));

    /// <summary>API: bỏ tạm ẩn thông báo.</summary>
    [HttpDelete("api/workspaces/{slug}/notifications/{id}/snooze/")]
    public Task<IResult> Unsnooze([FromRoute] string id) =>
        Op(HttpContext, id, "Failed to unsnooze", (nid, uid, t) => notificationService.UnsnoozeAsync(nid, uid, t));

    /// <summary>API: tạm ẩn thông báo.</summary>
    [HttpPost("api/workspaces/{slug}/notifications/{id}/snooze/")]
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
        return await Run(HttpContext, async () =>
        {
            await notificationService.SnoozeAsync(nid, HttpContext.Me().Id, until.UtcDateTime, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to snooze", e => e switch
        {
            NotifException { Code: NotifError.Forbidden } => Er(404, "Not found"),
            NotifException { Code: NotifError.InvalidSnooze } => Er(400, "Snooze time must be in the future"),
            _ => null,
        });
    }

    /// <summary>API: lấy tuỳ chọn thông báo của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/notification-preferences/")]
    public Task<IResult> GetWorkspacePreferences([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        {
            var wsId = await WorkspaceForMember(workspaceService, slug, HttpContext);
            return Results.Ok((await notifPrefStore.ResolveAsync(HttpContext.Me().Id, wsId, null, HttpContext.RequestAborted) ?? new NotifPref()).ToJson());
        }, "Failed to load preferences", WsPrefMap);

    /// <summary>API: cập nhật tuỳ chọn thông báo của workspace.</summary>
    [HttpPut("api/workspaces/{slug}/notification-preferences/")]
    public async Task<IResult> UpdateWorkspacePreferences([FromRoute] string slug)
    {
        return await Run(HttpContext, async () =>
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
        }, "Failed to save preferences", WsPrefMap);
    }

    /// <summary>API: lấy tuỳ chọn thông báo của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/notification-preferences/")]
    public Task<IResult> GetProjectPreferences(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Er(400, "Invalid project ID"));
        }
        return Run(HttpContext, async () =>
        {
            var a = await projectService.GetWithRoleAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.Ok((await notifPrefStore.ResolveAsync(HttpContext.Me().Id, a.Workspace.Id, pid, HttpContext.RequestAborted) ?? new NotifPref()).ToJson());
        }, "Failed to load preferences", ProjPrefMap);
    }

    /// <summary>API: cập nhật tuỳ chọn thông báo của project.</summary>
    [HttpPut("api/workspaces/{slug}/projects/{projectId}/notification-preferences/")]
    public async Task<IResult> UpdateProjectPreferences(
        [FromRoute] string slug,
        [FromRoute] string projectId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Er(400, "Invalid project ID");
        }
        return await Run(HttpContext, async () =>
        {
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
        }, "Failed to save preferences", ProjPrefMap);
    }
}
