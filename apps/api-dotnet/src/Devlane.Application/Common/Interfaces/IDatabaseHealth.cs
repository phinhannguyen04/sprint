namespace Devlane.Application.Common.Interfaces;

public interface IDatabaseHealth
{
    Task PingAsync(CancellationToken ct);
}
