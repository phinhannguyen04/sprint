using RabbitMQ.Client;

namespace Devlane.Infrastructure.Messaging;

/// <summary>Owns the RabbitMQ connection (null Connection when unreachable).</summary>
public sealed class RabbitMqHub : IAsyncDisposable
{
    public IConnection? Connection { get; }
    private RabbitMqHub(IConnection? c) => Connection = c;

    public static RabbitMqHub Connect(string url, ILogger log)
    {
        try
        {
            var factory = new ConnectionFactory
            {
                Uri = new Uri(url),
                RequestedConnectionTimeout = TimeSpan.FromSeconds(3),
                AutomaticRecoveryEnabled = true,
            };
            var conn = factory.CreateConnectionAsync().GetAwaiter().GetResult();
            log.LogInformation("rabbitmq connected");
            return new RabbitMqHub(conn);
        }
        catch (Exception ex)
        {
            log.LogWarning("rabbitmq unavailable, queue disabled: {Error}", ex.Message);
            return new RabbitMqHub(null);
        }
    }

    public async ValueTask DisposeAsync() { if (Connection is not null) { try { await Connection.CloseAsync(); } catch { } } }
}
