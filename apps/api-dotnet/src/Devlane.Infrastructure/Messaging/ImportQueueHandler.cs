using System.Text.Json;
using Devlane.Application.Integrations;
using Devlane.Application.Messaging;

namespace Devlane.Infrastructure.Messaging;

/// <summary>Consumes the imports queue (Go: queue.HandleImport).</summary>
public sealed class ImportQueueHandler(IServiceProvider sp) : IQueueHandler
{
    public string Queue => Queues.Imports;

    /// <inheritdoc />
    public async Task HandleAsync(byte[] body, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("type").GetString() != Queues.TaskImportRun)
        {
            return;
        }
        var p = doc.RootElement.GetProperty("payload").Deserialize<ImportPayload>()!;
        await sp.GetRequiredService<ImporterService>().RunAsync(p.ImporterId, ct);
    }
}
