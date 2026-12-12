using RabbitMQ.Client;

namespace Devlane.Infrastructure.Messaging;

/// <summary>Owns the RabbitMQ connection (null Connection when unreachable).</summary>
public sealed class RabbitMqHub : IAsyncDisposable
{
    public IConnection? Connection { get; }
    /// <summary>Khởi tạo hub với kết nối RabbitMQ.</summary>
    private RabbitMqHub(IConnection? c) => Connection = c;

    /// <summary>Kết nối RabbitMQ, trả về hub rỗng nếu thất bại.</summary>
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

    /// <summary>Đóng kết nối RabbitMQ.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Connection is not null)
        {
            try
            {
                await Connection.CloseAsync();
            }
            catch { }
        }
    }
}
