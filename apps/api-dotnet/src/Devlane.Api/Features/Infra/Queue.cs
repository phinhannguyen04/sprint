using System.Text.Json;
using System.Text.Json.Serialization;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Devlane.Api.Features.Infra;

/// <summary>Queue names and task types (port of Go internal/queue/queue.go).</summary>
public static class Queues
{
    public const string Emails = "devlane.emails";
    public const string Webhooks = "devlane.webhooks";
    public const string Imports = "devlane.imports";
    public const string Slack = "devlane.slack";
    public const string Default = "devlane.default";
    public static readonly string[] All = [Emails, Webhooks, Imports, Slack, Default];

    public const string TaskSendEmail = "send_email";
    public const string TaskWebhookDeliver = "webhook_deliver";
    public const string TaskSlackPost = "slack_post";
    public const string TaskImportRun = "import_run";
}

public sealed class SendEmailPayload
{
    [JsonPropertyName("to")] public string To { get; set; } = "";
    [JsonPropertyName("subject")] public string Subject { get; set; } = "";
    [JsonPropertyName("body")] public string Body { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("invite_url"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? InviteUrl { get; set; }
    [JsonPropertyName("extra"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, string>? Extra { get; set; }
}

public sealed class WebhookPayload
{
    [JsonPropertyName("webhook_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? WebhookId { get; set; }
    [JsonPropertyName("workspace_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? WorkspaceId { get; set; }
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("secret"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Secret { get; set; }
    [JsonPropertyName("event")] public string Event { get; set; } = "";
    [JsonPropertyName("payload")] public Dictionary<string, object?>? Payload { get; set; }
}

public sealed class ImportPayload
{
    [JsonPropertyName("importer_id")] public string ImporterId { get; set; } = "";
}

public sealed class SlackPostPayload
{
    [JsonPropertyName("workspace_integration_id")] public string WorkspaceIntegrationId { get; set; } = "";
    [JsonPropertyName("channel_id")] public string ChannelId { get; set; } = "";
    [JsonPropertyName("text")] public string Text { get; set; } = "";
    [JsonPropertyName("blocks")] public object? Blocks { get; set; }
}

/// <summary>Publishes tasks to RabbitMQ. When the broker is down this is <see cref="NullQueuePublisher"/> (Enabled=false, publishes are dropped and return false).</summary>
public interface IQueuePublisher
{
    bool Enabled { get; }
    Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default);
    Task<bool> PublishSendEmailAsync(SendEmailPayload payload, CancellationToken ct = default);
    Task<bool> PublishWebhookAsync(WebhookPayload payload, CancellationToken ct = default);
    Task<bool> PublishImportAsync(ImportPayload payload, CancellationToken ct = default);
    Task<bool> PublishSlackPostAsync(SlackPostPayload payload, CancellationToken ct = default);
}

public abstract class QueuePublisherBase : IQueuePublisher
{
    public abstract bool Enabled { get; }
    public abstract Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default);
    public Task<bool> PublishSendEmailAsync(SendEmailPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Emails, new { type = Queues.TaskSendEmail, payload = p }, ct);
    public Task<bool> PublishWebhookAsync(WebhookPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Webhooks, new { type = Queues.TaskWebhookDeliver, payload = p }, ct);
    public Task<bool> PublishImportAsync(ImportPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Imports, new { type = Queues.TaskImportRun, payload = p }, ct);
    public Task<bool> PublishSlackPostAsync(SlackPostPayload p, CancellationToken ct = default) =>
        PublishJsonAsync(Queues.Slack, new { type = Queues.TaskSlackPost, payload = p }, ct);
}

public sealed class NullQueuePublisher : QueuePublisherBase
{
    public override bool Enabled => false;
    public override Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default) => Task.FromResult(false);
}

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

public sealed class RabbitMqPublisher : QueuePublisherBase
{
    private readonly IChannel _ch;
    private readonly ILogger _log;
    private readonly SemaphoreSlim _gate = new(1, 1); // IChannel is not safe for concurrent publishes
    private RabbitMqPublisher(IChannel ch, ILogger log) { _ch = ch; _log = log; }
    public override bool Enabled => true;

    public static RabbitMqPublisher? Create(RabbitMqHub hub, ILogger log)
    {
        if (hub.Connection is null) return null;
        try
        {
            var ch = hub.Connection.CreateChannelAsync().GetAwaiter().GetResult();
            foreach (var q in Queues.All)
                ch.QueueDeclareAsync(q, durable: true, exclusive: false, autoDelete: false).GetAwaiter().GetResult();
            return new RabbitMqPublisher(ch, log);
        }
        catch (Exception ex) { log.LogWarning("queue publisher: {Error}", ex.Message); return null; }
    }

    public override async Task<bool> PublishJsonAsync(string queue, object body, CancellationToken ct = default)
    {
        if (!Queues.All.Contains(queue)) throw new ArgumentException("unknown queue: " + queue);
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
        finally { _gate.Release(); }
    }
}

/// <summary>A handler for one queue's messages (body = raw JSON {"type":..,"payload":..}). Other features may register more (imports, slack).</summary>
public interface IQueueHandler
{
    string Queue { get; }
    /// <summary>Throw to trigger the retry path (republish with x-retry-count, max 3 retries).</summary>
    Task HandleAsync(byte[] body, CancellationToken ct);
}

public sealed class EmailQueueHandler(IMailSender mail, ILogger<EmailQueueHandler> log) : IQueueHandler
{
    public string Queue => Queues.Emails;
    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskSendEmail) return;
        var p = doc.RootElement.GetProperty("payload").Deserialize<SendEmailPayload>()!;
        MailLog.SendAttempt(log, p.To, p.Subject, p.Kind, p.InviteUrl);
        try { await mail.SendAsync(p.To, p.Subject, p.Body, ct); }
        catch (Exception ex) { MailLog.Failed(log, p.To, p.Subject, p.InviteUrl, ex); throw; }
        MailLog.Sent(log, p.To, p.Subject, p.InviteUrl);
    }
}

public sealed class WebhookQueueHandler(IWebhookDispatcher dispatcher) : IQueueHandler
{
    public string Queue => Queues.Webhooks;
    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskWebhookDeliver) return;
        var p = doc.RootElement.GetProperty("payload").Deserialize<WebhookPayload>()!;
        await dispatcher.DeliverAsync(p, ct);
    }
}

/// <summary>In-process consumer (port of queue.Consumer). Does nothing when the broker is unreachable.</summary>
public sealed class QueueConsumerService(RabbitMqHub hub, IEnumerable<IQueueHandler> handlers, ILogger<QueueConsumerService> log) : BackgroundService
{
    private const int MaxRetries = 3;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await Task.Yield();
        if (hub.Connection is null) return;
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
        catch (Exception ex) { log.LogWarning("queue consumer: {Error}", ex.Message); }
    }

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
                retry = v switch { long l => l, int i => i, _ => 0 };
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
                try { await ch.BasicNackAsync(ea.DeliveryTag, false, true, ct); } catch { }
            }
        }
    }
}
