using Devlane.Application.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Devlane.Infrastructure.Messaging;

/// <summary>In-process consumer (port of queue.Consumer). Does nothing when the broker is unreachable.</summary>
public sealed class QueueConsumerService(RabbitMqHub hub, IEnumerable<IQueueHandler> handlers, ILogger<QueueConsumerService> log) : BackgroundService
{
    private const int MaxRetries = 3;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await Task.Yield();
        if (hub.Connection is null)
        {
            return;
        }
        try
        {
            var ch = await hub.Connection.CreateChannelAsync(cancellationToken: stop);
            foreach (var h in handlers.GroupBy(x => x.Queue).Select(g => g.First()))
            {
                var handler = h;
                await ch.QueueDeclareAsync(handler.Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stop);
                var consumer = new AsyncEventingBasicConsumer(ch);
                consumer.ReceivedAsync += (_, ea) => HandleAsync(ch, handler, ea, stop);
                await ch.BasicConsumeAsync(handler.Queue, autoAck: false, consumer, stop);
            }
            await Task.Delay(Timeout.Infinite, stop);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            log.LogWarning("queue consumer: {Error}", ex.Message);
        }
    }

    /// <summary>Xử lý một thông điệp hàng đợi: ack khi thành công, thử lại khi lỗi.</summary>
    private async Task HandleAsync(IChannel ch, IQueueHandler h, BasicDeliverEventArgs ea, CancellationToken ct)
    {
        var body = ea.Body.ToArray();
        try
        {
            await h.HandleAsync(body, ct);
            await ch.BasicAckAsync(ea.DeliveryTag, false, ct);
        }
        catch (Exception err) when (err is not OperationCanceledException)
        {
            long retry = 0;
            if (ea.BasicProperties.Headers is { } hd && hd.TryGetValue("x-retry-count", out var v))
            {
                retry = v switch { long l => l, int i => i, _ => 0 };
            }
            if (retry >= MaxRetries)
            {
                log.LogError("task permanently failed, discarding queue={Queue} retries={Retries} error={Error}", h.Queue, retry, err.Message);
                await ch.BasicAckAsync(ea.DeliveryTag, false, ct);
                return;
            }
            log.LogWarning("task failed, retrying queue={Queue} retry={Retry} error={Error}", h.Queue, retry + 1, err.Message);
            try
            {
                var props = new BasicProperties
                {
                    DeliveryMode = DeliveryModes.Persistent,
                    ContentType = ea.BasicProperties.ContentType,
                    Headers = new Dictionary<string, object?> { ["x-retry-count"] = retry + 1 },
                };
                await ch.BasicPublishAsync("", h.Queue, false, props, body, ct);
                await ch.BasicAckAsync(ea.DeliveryTag, false, ct);
            }
            catch (Exception pubErr)
            {
                log.LogError("failed to republish for retry queue={Queue}: {Error}", h.Queue, pubErr.Message);
                try
                {
                    await ch.BasicNackAsync(ea.DeliveryTag, false, true, ct);
                }
                catch { }
            }
        }
    }
}
