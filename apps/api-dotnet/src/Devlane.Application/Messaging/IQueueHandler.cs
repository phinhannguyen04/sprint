namespace Devlane.Application.Messaging;

/// <summary>A handler for one queue's messages (body = raw JSON {"type":..,"payload":..}). Other features may register more (imports, slack).</summary>
public interface IQueueHandler
{
    string Queue { get; }
    /// <summary>Throw to trigger the retry path (republish with x-retry-count, max 3 retries).</summary>
    Task HandleAsync(byte[] body, CancellationToken ct);
}
