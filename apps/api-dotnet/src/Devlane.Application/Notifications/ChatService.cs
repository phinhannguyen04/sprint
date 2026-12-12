using Devlane.Application.Realtime;
using Devlane.Application.Workspaces;
using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>Port of service.ChatService.</summary>
public sealed class ChatService(IDirectMessageStore dm, WorkspaceService wss, IWorkspaceStore ws, IRealtimeHub hub)
{
    private const int MaxBody = 4000;

    public sealed record Conversation(Guid PeerId, DirectMessage? LastMessage, long Unread)
    {
        /// <summary>Chuyển thông tin cuộc trò chuyện thành object JSON.</summary>
        public Dictionary<string, object?> ToJson()
        {
            var d = new Dictionary<string, object?> { ["peer_id"] = PeerId.ToString() };
            if (LastMessage is not null)
            {
                d["last_message"] = LastMessage.ToJson();
            }
            d["unread"] = Unread;
            return d;
        }
    }

    /// <summary>Lấy id workspace của người dùng; ném lỗi nếu không được chat.</summary>
    private async Task<Guid> WorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        try
        {
            return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id;
        }
        catch (WorkspaceException)
        {
            throw new NotifException(NotifError.ChatForbidden);
        }
    }

    /// <summary>Kiểm tra người dùng có phải thành viên workspace hay không.</summary>
    private async Task<bool> IsMemberAsync(Guid workspaceId, Guid userId, CancellationToken ct) =>
        await ws.GetMemberRoleAsync(workspaceId, userId, ct) is not null;

    /// <summary>Liệt kê các cuộc trò chuyện, mới nhất trước.</summary>
    public async Task<List<Conversation>> ConversationsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await WorkspaceAsync(slug, userId, ct);
        var sums = await dm.ListConversationsAsync(w, userId, ct);
        sums.Sort((a, b) => b.LastMessage.CreatedAt.CompareTo(a.LastMessage.CreatedAt));
        var seen = new HashSet<Guid>();
        var outList = new List<Conversation>();
        foreach (var s in sums)
        {
            seen.Add(s.PeerId);
            outList.Add(new Conversation(s.PeerId, s.LastMessage, s.Unread));
        }
        foreach (var m in await ws.ListMembersAsync(w, ct))
        {
            if (m.MemberId == userId || !seen.Add(m.MemberId))
            {
                continue;
            }
            outList.Add(new Conversation(m.MemberId, null, 0));
        }
        return outList;
    }

    /// <summary>Lấy tin nhắn với một thành viên và đánh dấu đã đọc.</summary>
    public async Task<List<DirectMessage>> MessagesAsync(string slug, Guid userId, Guid peerId, DateTime? after, CancellationToken ct)
    {
        var w = await WorkspaceAsync(slug, userId, ct);
        if (!await IsMemberAsync(w, peerId, ct))
        {
            throw new NotifException(NotifError.ChatForbidden);
        }
        var msgs = await dm.ListBetweenAsync(w, userId, peerId, after, 200, ct);
        try
        {
            await dm.MarkThreadReadAsync(w, userId, peerId, ct);
        }
        catch (Exception) { /* best effort, as in Go */ }
        return msgs;
    }

    /// <summary>Gửi tin nhắn trực tiếp cho một thành viên và phát sự kiện realtime.</summary>
    public async Task<DirectMessage> SendAsync(string slug, Guid userId, Guid peerId, string body, CancellationToken ct)
    {
        body = body.Trim();
        if (body == "")
        {
            throw new NotifException(NotifError.ChatEmpty);
        }
        if (System.Text.Encoding.UTF8.GetByteCount(body) > MaxBody)
        {
            throw new NotifException(NotifError.ChatTooLong);
        }
        if (userId == peerId)
        {
            throw new NotifException(NotifError.ChatSelf);
        }
        var w = await WorkspaceAsync(slug, userId, ct);
        if (!await IsMemberAsync(w, peerId, ct))
        {
            throw new NotifException(NotifError.ChatForbidden);
        }
        var m = new DirectMessage { WorkspaceId = w, SenderId = userId, ReceiverId = peerId, Body = body };
        await dm.CreateAsync(m, ct);
        hub.Publish(peerId, new RealtimeEvent("chat", w, PeerId: userId));
        hub.Publish(userId, new RealtimeEvent("chat", w, PeerId: peerId));
        return m;
    }

    /// <summary>Đếm số tin nhắn chưa đọc.</summary>
    public async Task<long> UnreadCountAsync(string slug, Guid userId, CancellationToken ct) =>
        await dm.CountUnreadAsync(await WorkspaceAsync(slug, userId, ct), userId, ct);
}
