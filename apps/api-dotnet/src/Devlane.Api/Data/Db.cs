using System.Data;
using Dapper;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Api.Data;

public interface IDbConnectionFactory
{
    Task<IDbConnection> OpenAsync(CancellationToken ct = default);
}

public sealed class OracleConnectionFactory(string connectionString) : IDbConnectionFactory
{
    public async Task<IDbConnection> OpenAsync(CancellationToken ct = default)
    {
        var conn = new OracleConnection(connectionString);
        await conn.OpenAsync(ct);
        return conn;
    }
}

/// <summary>
/// Oracle has no UUID type: Guid is stored as VARCHAR2(36). ODP.NET cannot bind Guid, so stores pass ids as strings
/// (id.ToString()); reading VARCHAR2 into Guid properties is handled by Dapper.
/// </summary>
public static class DapperSetup
{
    public static void Configure()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        SqlMapper.AddTypeHandler(new GuidReadHandler());
        SqlMapper.AddTypeHandler(new NullableGuidReadHandler());
    }

    // Read-only: Dapper marks handled types DbType.Object, which ODP.NET rejects, so never bind a Guid parameter.
    private sealed class GuidReadHandler : SqlMapper.TypeHandler<Guid>
    {
        public override Guid Parse(object value) => Guid.Parse((string)value);
        public override void SetValue(IDbDataParameter p, Guid v) => throw new NotSupportedException("Pass Guid parameters as v.ToString()");
    }

    private sealed class NullableGuidReadHandler : SqlMapper.TypeHandler<Guid?>
    {
        public override Guid? Parse(object value) => value is null or DBNull ? null : Guid.Parse((string)value);
        public override void SetValue(IDbDataParameter p, Guid? v) => throw new NotSupportedException("Pass Guid parameters as v.ToString()");
    }
}
