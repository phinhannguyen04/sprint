using System.Threading.Channels;

namespace Devlane.Application.Realtime;

public sealed class RealtimeSubscription(ChannelReader<RealtimeEvent> reader, Action unsubscribe) : IDisposable
{
    public ChannelReader<RealtimeEvent> Reader { get; } = reader;
    public void Dispose() => unsubscribe();
}
