namespace Devlane.Application.Realtime;

/// <summary>In-process pub/sub used to push inbox events to browsers over SSE. Other features inject this to publish.</summary>
public interface IRealtimeHub
{
    /// <summary>Delivers e to every open stream of the user. Never blocks; a slow client just misses the hint.</summary>
    void Publish(Guid userId, RealtimeEvent e);

    /// <summary>Registers a stream; dispose the returned subscription to unsubscribe.</summary>
    RealtimeSubscription Subscribe(Guid userId);
}
