using System.Data;

namespace Devlane.Infrastructure.Persistence;

public interface IDbConnectionFactory
{
    Task<IDbConnection> OpenAsync(CancellationToken ct = default);
}
