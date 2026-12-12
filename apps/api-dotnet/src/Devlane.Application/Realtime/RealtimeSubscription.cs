using System.Threading.Channels;

namespace Devlane.Application.Realtime;

public sealed class RealtimeSubscription(ChannelReader<RealtimeEvent> reader, Action unsubscribe) : IDisposable
{
    public ChannelReader<RealtimeEvent> Reader { get; } = reader;
    /// <summary>Huỷ đăng ký nhận sự kiện.</summary>
    public void Dispose() => unsubscribe();
}
