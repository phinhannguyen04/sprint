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
public sealed class ChatController(
    ChatService chatService
) : NotificationsAnalyticsControllerBase
{
    /// <summary>API: liệt kê các cuộc trò chuyện.</summary>
    [HttpGet("api/workspaces/{slug}/chat/conversations/")]
    public Task<IResult> ListConversations([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        Results.Ok((await chatService.ConversationsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToJson())), "Failed to list conversations", ChatMap);

    /// <summary>API: đếm tin nhắn chưa đọc.</summary>
    [HttpGet("api/workspaces/{slug}/chat/unread-count/")]
    public Task<IResult> GetUnreadCount([FromRoute] string slug) =>
        Run(HttpContext, async () =>
        Results.Ok(new { total = await chatService.UnreadCountAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted) }), "Failed to count messages", ChatMap);

    /// <summary>API: lấy tin nhắn với một thành viên.</summary>
    [HttpGet("api/workspaces/{slug}/chat/{userId}/messages/")]
    public Task<IResult> ListMessages([FromRoute] string slug, [FromRoute] string userId)
    {
        if (!Guid.TryParse(userId, out var peer))
        {
            return Task.FromResult(Er(400, "Invalid user id"));
        }
        DateTime? after = null;
        var a = (string?)Request.Query["after"];
        if (!string.IsNullOrEmpty(a))
        {
            if (!DateTimeOffset.TryParse(a, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) || !a.Contains('T'))
            {
                return Task.FromResult(Er(400, "Invalid after"));
            }
            after = t.UtcDateTime;
        }
        return Run(HttpContext, async () => Results.Ok((await chatService.MessagesAsync(slug, HttpContext.Me().Id, peer, after, HttpContext.RequestAborted)).Select(m => m.ToJson())),
            "Failed to load messages", ChatMap);
    }

    /// <summary>API: gửi tin nhắn.</summary>
    [HttpPost("api/workspaces/{slug}/chat/{userId}/messages/")]
    public async Task<IResult> CreateMessage([FromRoute] string slug, [FromRoute] string userId)
    {
        if (!Guid.TryParse(userId, out var peer))
        {
            return Er(400, "Invalid user id");
        }
        var b = await Body<ChatBody>(HttpContext);
        if (b is null)
        {
            return Er(400, "Invalid request");
        }
        return await Run(HttpContext, async () => Results.Json((await chatService.SendAsync(slug, HttpContext.Me().Id, peer, b.Body ?? "", HttpContext.RequestAborted)).ToJson(), statusCode: 201),
            "Failed to send message", ChatMap);
    }
}
