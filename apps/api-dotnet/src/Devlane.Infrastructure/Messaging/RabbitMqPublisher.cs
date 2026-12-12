using System.Text.Json;
using Devlane.Application.Messaging;
using RabbitMQ.Client;

namespace Devlane.Infrastructure.Messaging;

public sealed class RabbitMqPublisher : QueuePublisherBase
{
    private readonly IChannel _ch;
    private readonly ILogger _log;
    private readonly SemaphoreSlim _gate = new(1, 1); // IChannel is not safe for concurrent publishes
    /// <summary>Khởi tạo publisher với channel và logger.</summary>
    private RabbitMqPublisher(IChannel ch, ILogger log)
    {
        _ch = ch;
        _log = log;
    }
    public override bool Enabled => true;

    /// <summary>Tạo publisher và khai báo các hàng đợi, null nếu không có kết nối.</summary>
    public static RabbitMqPublisher? Create(RabbitMqHub hub, ILogger log)
    {
        if (hub.Connection is null)
        {
            return null;
        }
        try
        {
            var ch = hub.Connection.CreateChannelAsync().GetAwaiter().GetResult();
            foreach (var q in Queues.All)
            {
                ch.QueueDeclareAsync(q, durable: true, exclusive: false, autoDelete: false).GetAwaiter().GetResult();
            }
            return new RabbitMqPublisher(ch, log);
        }
        catch (Exception ex)
        {
            log.LogWarning("queue publisher: {Error}", ex.Message);
            return null;
        }
    }

    /// <inheritdoc />
    public override async Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default)
    {
        if (!Queues.All.Contains(queue))
        {
            throw new ArgumentException("unknown queue: " + queue);
        }
        var data = JsonSerializer.SerializeToUtf8Bytes(body);
        await _gate.WaitAsync(ct);
        try
        {
            var props = new BasicProperties
            {
                DeliveryMode = DeliveryModes.Persistent,
                ContentType = "application/json",
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
            };
            await _ch.BasicPublishAsync("", queue, false, props, data, ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning("queue publish failed queue={Queue}: {Error}", queue, ex.Message);
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }
}
