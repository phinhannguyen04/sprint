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
public sealed class ChatController(
    ChatService chatService
) : NotificationsAnalyticsControllerBase
{
    /// <summary>API: liệt kê các cuộc trò chuyện.</summary>
    [HttpGet("api/workspaces/{slug}/chat/conversations/")]
    [ChatErrors("Failed to list conversations")]
    public async Task<IResult> ListConversations([FromRoute] string slug) =>
        Results.Ok((await chatService.ConversationsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)));

    /// <summary>API: đếm tin nhắn chưa đọc.</summary>
    [HttpGet("api/workspaces/{slug}/chat/unread-count/")]
    [ChatErrors("Failed to count messages")]
    public async Task<IResult> GetUnreadCount([FromRoute] string slug) =>
        Results.Ok(new { total = await chatService.UnreadCountAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted) });

    /// <summary>API: lấy tin nhắn với một thành viên.</summary>
    [HttpGet("api/workspaces/{slug}/chat/{userId}/messages/")]
    [ChatErrors("Failed to load messages")]
    public async Task<IResult> ListMessages([FromRoute] string slug, [RouteGuid("Invalid user id")] Guid userId)
    {
        DateTime? after = null;
        var a = (string?)Request.Query["after"];
        if (!string.IsNullOrEmpty(a))
        {
            if (!DateTimeOffset.TryParse(a, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) || !a.Contains('T'))
            {
                return Err(400, "Invalid after");
            }
            after = t.UtcDateTime;
        }
        return Results.Ok((await chatService.MessagesAsync(slug, HttpContext.Me().Id, userId, after, HttpContext.RequestAborted)).Select(m => m.ToResponse()));
    }

    /// <summary>API: gửi tin nhắn.</summary>
    [HttpPost("api/workspaces/{slug}/chat/{userId}/messages/")]
    [ChatErrors("Failed to send message")]
    public async Task<IResult> CreateMessage([FromRoute] string slug, [RouteGuid("Invalid user id")] Guid userId, [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] CreateChatMessageRequest? b)
    {
        if (b is null)
        {
            return Err(400, "Invalid request");
        }
        return Results.Json((await chatService.SendAsync(slug, HttpContext.Me().Id, userId, b.Body ?? "", HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }
}
