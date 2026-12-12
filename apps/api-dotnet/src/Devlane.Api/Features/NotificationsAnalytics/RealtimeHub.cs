using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Devlane.Api.Features.NotificationsAnalytics;

/// <summary>Pushed to a user's open SSE streams. Type is "notification", "chat" or "poker".</summary>
public sealed record RealtimeEvent(string Type, Guid WorkspaceId, Guid? PeerId = null, Guid? IssueId = null)
{
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["type"] = Type, ["workspace_id"] = WorkspaceId.ToString() };
        if (PeerId is not null) d["peer_id"] = PeerId.Value.ToString();
        if (IssueId is not null) d["issue_id"] = IssueId.Value.ToString();
        return d;
    }
}

/// <summary>In-process pub/sub used to push inbox events to browsers over SSE. Other features inject this to publish.</summary>
public interface IRealtimeHub
{
    /// <summary>Delivers e to every open stream of the user. Never blocks; a slow client just misses the hint.</summary>
    void Publish(Guid userId, RealtimeEvent e);

    /// <summary>Registers a stream; dispose the returned subscription to unsubscribe.</summary>
    RealtimeSubscription Subscribe(Guid userId);
}

public sealed class RealtimeSubscription(ChannelReader<RealtimeEvent> reader, Action unsubscribe) : IDisposable
{
    public ChannelReader<RealtimeEvent> Reader { get; } = reader;
    public void Dispose() => unsubscribe();
}

public sealed class RealtimeHub : IRealtimeHub
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Channel<RealtimeEvent>, byte>> _subs = new();

    public RealtimeSubscription Subscribe(Guid userId)
    {
        var ch = Channel.CreateBounded<RealtimeEvent>(new BoundedChannelOptions(16) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
        _subs.GetOrAdd(userId, _ => new()).TryAdd(ch, 0);
        return new RealtimeSubscription(ch.Reader, () =>
        {
            if (_subs.TryGetValue(userId, out var set))
            {
                set.TryRemove(ch, out _);
                if (set.IsEmpty) _subs.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<Channel<RealtimeEvent>, byte>>(userId, set));
            }
        });
    }

    public void Publish(Guid userId, RealtimeEvent e)
    {
        if (!_subs.TryGetValue(userId, out var set)) return;
        foreach (var ch in set.Keys) ch.Writer.TryWrite(e);
    }
}
