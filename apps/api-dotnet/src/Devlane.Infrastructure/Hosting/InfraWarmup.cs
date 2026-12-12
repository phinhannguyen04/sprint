using Devlane.Application.Caching;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Messaging;

namespace Devlane.Infrastructure.Hosting;

public sealed class InfraWarmup(IServiceProvider sp) : BackgroundService
{
    /// <inheritdoc />
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.Run(() =>
    {
        _ = sp.GetRequiredService<IRedisService>();
        _ = sp.GetRequiredService<IQueuePublisher>();
        _ = sp.GetRequiredService<IObjectStorage>();
    }, stoppingToken);
}
