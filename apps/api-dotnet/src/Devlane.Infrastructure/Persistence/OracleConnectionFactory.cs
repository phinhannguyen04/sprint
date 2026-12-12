using System.Data;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence;

public sealed class OracleConnectionFactory(string connectionString) : IDbConnectionFactory
{
    /// <inheritdoc />
    public async Task<IDbConnection> OpenAsync(CancellationToken ct = default)
    {
        var conn = new OracleConnection(connectionString);
        await conn.OpenAsync(ct);
        return conn;
    }
}
