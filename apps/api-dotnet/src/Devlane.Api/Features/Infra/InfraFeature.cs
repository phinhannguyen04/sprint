using Devlane.Api.Config;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Devlane.Api.Features.Infra;

/// <summary>
/// Optional infrastructure: Redis, RabbitMQ (+in-process consumer), MinIO/S3, SMTP mail, webhook delivery.
/// Every service has a disabled/null implementation, so a missing broker/cache/bucket only logs a warning.
/// </summary>
public sealed class InfraFeature : IFeature
{
    public void Register(IServiceCollection services, AppConfig cfg)
    {
        services.AddSingleton<IRedisService>(sp =>
        {
            var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Redis");
            int.TryParse(Environment.GetEnvironmentVariable("REDIS_DB"), out var db);
            return (IRedisService?)RedisService.TryConnect(cfg.RedisAddr, Environment.GetEnvironmentVariable("REDIS_PASSWORD"), db, log)
                   ?? new NullRedisService();
        });

        services.AddSingleton(sp => RabbitMqHub.Connect(cfg.RabbitMqUrl, sp.GetRequiredService<ILoggerFactory>().CreateLogger("RabbitMQ")));
        services.AddSingleton<IQueuePublisher>(sp =>
            (IQueuePublisher?)RabbitMqPublisher.Create(sp.GetRequiredService<RabbitMqHub>(), sp.GetRequiredService<ILoggerFactory>().CreateLogger("RabbitMQ"))
            ?? new NullQueuePublisher());
        services.AddSingleton<IQueueHandler, EmailQueueHandler>();
        services.AddSingleton<IQueueHandler, WebhookQueueHandler>();
        services.AddHostedService<QueueConsumerService>();

        services.AddSingleton<IObjectStorage>(sp =>
            (IObjectStorage?)S3ObjectStorage.TryConnect(cfg, sp.GetRequiredService<ILoggerFactory>().CreateLogger("MinIO"))
            ?? new NullObjectStorage());

        // TODO(instance settings): replace with a provider backed by instance_settings "email" once Features/Instance lands.
        services.TryAddSingleton<ISmtpSettingsProvider, EnvSmtpSettingsProvider>();
        services.TryAddSingleton<IMailSender, SmtpMailSender>();
        services.TryAddSingleton<IWebhookLogSink, NullWebhookLogSink>();
        services.TryAddSingleton<IWebhookDispatcher, HttpWebhookDispatcher>();

        // Connect to Redis/MinIO eagerly at startup (warn-only) instead of on the first request.
        services.AddHostedService<InfraWarmup>();
    }

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root) => UploadEndpoints.Map(api);
}

internal sealed class InfraWarmup(IServiceProvider sp) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.Run(() =>
    {
        _ = sp.GetRequiredService<IRedisService>();
        _ = sp.GetRequiredService<IQueuePublisher>();
        _ = sp.GetRequiredService<IObjectStorage>();
    }, stoppingToken);
}
