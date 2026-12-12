using System.Collections.Concurrent;
using System.Threading.Channels;
using Devlane.Application.Realtime;

namespace Devlane.Infrastructure.Realtime;

public sealed class RealtimeHub : IRealtimeHub
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Channel<RealtimeEvent>, byte>> _subs = new();

    /// <inheritdoc />
    public RealtimeSubscription Subscribe(Guid userId)
    {
        var ch = Channel.CreateBounded<RealtimeEvent>(new BoundedChannelOptions(16) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
        _subs.GetOrAdd(userId, _ => new()).TryAdd(ch, 0);
        return new RealtimeSubscription(ch.Reader, () =>
        {
            if (_subs.TryGetValue(userId, out var set))
            {
                set.TryRemove(ch, out _);
                if (set.IsEmpty)
                {
                    _subs.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<Channel<RealtimeEvent>, byte>>(userId, set));
                }
            }
        });
    }

    /// <inheritdoc />
    public void Publish(Guid userId, RealtimeEvent e)
    {
        if (!_subs.TryGetValue(userId, out var set))
        {
            return;
        }
        foreach (var ch in set.Keys)
        {
            ch.Writer.TryWrite(e);
        }
    }
}
