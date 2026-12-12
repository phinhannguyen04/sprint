using Devlane.Api.Features.Projects;
using Devlane.Api.Services;
using Devlane.Api.Stores;

namespace Devlane.Api.Features.NotificationsAnalytics;

public enum NotifError { Forbidden, NotFound, InvalidSnooze, ChatForbidden, ChatEmpty, ChatTooLong, ChatSelf }
public sealed class NotifException(NotifError code) : Exception(code.ToString()) { public NotifError Code { get; } = code; }

/// <summary>
/// Port of the read side of service.NotificationService, plus <see cref="EmitAsync"/> for other features to create inbox rows
/// (preference-gated, pushes a realtime "notification" event).
/// </summary>
public sealed class NotificationService(NotificationStore ns, NotifPrefStore prefs, WorkspaceService wss, IRealtimeHub hub)
{
    private async Task<Guid?> WorkspaceIdAsync(string slug, Guid userId, CancellationToken ct)
    {
        if (slug == "") return null;
        try { return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id; }
        catch (WorkspaceException) { throw new NotifException(NotifError.Forbidden); }
    }

    public async Task<IReadOnlyList<Notification>> ListAsync(string slug, Guid userId, NotifListOpts o, CancellationToken ct) =>
        await ns.ListByReceiverAsync(userId, await WorkspaceIdAsync(slug, userId, ct), o, ct);

    public async Task<(long Total, long Mentions)> UnreadCountAsync(string slug, Guid userId, CancellationToken ct) =>
        await ns.CountUnreadAsync(userId, await WorkspaceIdAsync(slug, userId, ct), ct);

    public async Task MarkAllReadAsync(string slug, Guid userId, CancellationToken ct) =>
        await ns.MarkAllReadAsync(userId, await WorkspaceIdAsync(slug, userId, ct), ct);

    /// <summary>Loads the notification and verifies the caller is its receiver. Missing row => plain exception (Go: 500).</summary>
    private async Task OwnedAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var n = await ns.GetByIdAsync(id, ct) ?? throw new InvalidOperationException("notification not found");
        if (n.ReceiverId != userId) throw new NotifException(NotifError.Forbidden);
    }

    public async Task MarkReadAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.MarkReadAsync(id, u, ct); }
    public async Task MarkUnreadAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.MarkUnreadAsync(id, u, ct); }
    public async Task ArchiveAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.ArchiveAsync(id, u, ct); }
    public async Task UnarchiveAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.UnarchiveAsync(id, u, ct); }
    public async Task UnsnoozeAsync(Guid id, Guid u, CancellationToken ct) { await OwnedAsync(id, u, ct); await ns.UnsnoozeAsync(id, u, ct); }

    public async Task SnoozeAsync(Guid id, Guid u, DateTime until, CancellationToken ct)
    {
        if (until <= DateTime.UtcNow) throw new NotifException(NotifError.InvalidSnooze);
        await OwnedAsync(id, u, ct);
        await ns.SnoozeAsync(id, u, until, ct);
    }

    /// <summary>
    /// For other features: inserts one notification per receiver whose preference (resolved project -> workspace -> account) allows
    /// <paramref name="template"/>.Sender on the in-app channel, then pushes a realtime event. Never throws on the actor's own row
    /// (actor is excluded).
    /// </summary>
    public async Task EmitAsync(IEnumerable<Guid> receivers, Notification template, CancellationToken ct = default)
    {
        var rows = new List<Notification>();
        foreach (var r in receivers.Distinct().Where(r => r != Guid.Empty && r != template.TriggeredById))
        {
            var pref = await prefs.ResolveAsync(r, template.WorkspaceId, template.ProjectId, ct) ?? new NotifPref();
            if (!pref.Allows(template.Sender ?? "", false)) continue;
            rows.Add(new Notification
            {
                Id = Guid.NewGuid(), Title = template.Title, Message = template.Message, Sender = template.Sender, ReceiverId = r,
                WorkspaceId = template.WorkspaceId, ProjectId = template.ProjectId, TriggeredById = template.TriggeredById,
                EntityIdentifier = template.EntityIdentifier, EntityName = template.EntityName,
            });
        }
        if (rows.Count == 0) return;
        await ns.CreateManyAsync(rows, ct);
        foreach (var r in rows) hub.Publish(r.ReceiverId, new RealtimeEvent("notification", r.WorkspaceId));
    }

    public Task DeleteByEntityAsync(Guid entityId, CancellationToken ct = default) => ns.DeleteByEntityAsync(entityId, ct);
}

/// <summary>Port of service.ChatService.</summary>
public sealed class ChatService(DirectMessageStore dm, WorkspaceService wss, WorkspaceStore ws, IRealtimeHub hub)
{
    private const int MaxBody = 4000;

    public sealed record Conversation(Guid PeerId, DirectMessage? LastMessage, long Unread)
    {
        public Dictionary<string, object?> ToJson()
        {
            var d = new Dictionary<string, object?> { ["peer_id"] = PeerId.ToString() };
            if (LastMessage is not null) d["last_message"] = LastMessage.ToJson();
            d["unread"] = Unread;
            return d;
        }
    }

    private async Task<Guid> WorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        try { return (await wss.GetWithRoleAsync(slug, userId, ct)).Workspace.Id; }
        catch (WorkspaceException) { throw new NotifException(NotifError.ChatForbidden); }
    }

    private async Task<bool> IsMemberAsync(Guid workspaceId, Guid userId, CancellationToken ct) =>
        await ws.GetMemberRoleAsync(workspaceId, userId, ct) is not null;

    public async Task<List<Conversation>> ConversationsAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await WorkspaceAsync(slug, userId, ct);
        var sums = await dm.ListConversationsAsync(w, userId, ct);
        sums.Sort((a, b) => b.LastMessage.CreatedAt.CompareTo(a.LastMessage.CreatedAt));
        var seen = new HashSet<Guid>();
        var outList = new List<Conversation>();
        foreach (var s in sums) { seen.Add(s.PeerId); outList.Add(new Conversation(s.PeerId, s.LastMessage, s.Unread)); }
        foreach (var m in await ws.ListMembersAsync(w, ct))
        {
            if (m.MemberId == userId || !seen.Add(m.MemberId)) continue;
            outList.Add(new Conversation(m.MemberId, null, 0));
        }
        return outList;
    }

    public async Task<List<DirectMessage>> MessagesAsync(string slug, Guid userId, Guid peerId, DateTime? after, CancellationToken ct)
    {
        var w = await WorkspaceAsync(slug, userId, ct);
        if (!await IsMemberAsync(w, peerId, ct)) throw new NotifException(NotifError.ChatForbidden);
        var msgs = await dm.ListBetweenAsync(w, userId, peerId, after, 200, ct);
        try { await dm.MarkThreadReadAsync(w, userId, peerId, ct); } catch (Exception) { /* best effort, as in Go */ }
        return msgs;
    }

    public async Task<DirectMessage> SendAsync(string slug, Guid userId, Guid peerId, string body, CancellationToken ct)
    {
        body = body.Trim();
        if (body == "") throw new NotifException(NotifError.ChatEmpty);
        if (System.Text.Encoding.UTF8.GetByteCount(body) > MaxBody) throw new NotifException(NotifError.ChatTooLong);
        if (userId == peerId) throw new NotifException(NotifError.ChatSelf);
        var w = await WorkspaceAsync(slug, userId, ct);
        if (!await IsMemberAsync(w, peerId, ct)) throw new NotifException(NotifError.ChatForbidden);
        var m = new DirectMessage { WorkspaceId = w, SenderId = userId, ReceiverId = peerId, Body = body };
        await dm.CreateAsync(m, ct);
        hub.Publish(peerId, new RealtimeEvent("chat", w, PeerId: userId));
        hub.Publish(userId, new RealtimeEvent("chat", w, PeerId: peerId));
        return m;
    }

    public async Task<long> UnreadCountAsync(string slug, Guid userId, CancellationToken ct) =>
        await dm.CountUnreadAsync(await WorkspaceAsync(slug, userId, ct), userId, ct);
}
