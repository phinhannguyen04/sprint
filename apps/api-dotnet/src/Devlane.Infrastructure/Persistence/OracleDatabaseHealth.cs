using Dapper;
using Devlane.Application.Common.Interfaces;

namespace Devlane.Infrastructure.Persistence;

public sealed class OracleDatabaseHealth(IDbConnectionFactory db) : IDatabaseHealth
{
    /// <inheritdoc />
    public async Task PingAsync(CancellationToken ct)
    {
        using var conn = await db.OpenAsync(ct);
        await conn.ExecuteScalarAsync<int>("SELECT 1 FROM dual");
    }
}
