namespace Devlane.Infrastructure.Messaging;

public sealed class NullQueuePublisher : QueuePublisherBase
{
    public override bool Enabled => false;
    /// <inheritdoc />
    public override Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default) => Task.FromResult(false);
}
