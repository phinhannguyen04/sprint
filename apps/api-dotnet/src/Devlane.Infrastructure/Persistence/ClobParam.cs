using System.Data;
using Dapper;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence;

/// <summary>
/// Binds a string to a CLOB column. Dapper's default string binding sets an OracleParameter.Size that ODP.NET rejects for values
/// over 4000 chars, so any CLOB column that can hold long text (description, cover_image, JSON) must be passed through this.
/// </summary>
public sealed class ClobParam(string? value) : SqlMapper.ICustomQueryParameter
{
    /// <summary>Thêm tham số kiểu CLOB vào lệnh Oracle.</summary>
    public void AddParameter(IDbCommand command, string name)
    {
        var p = new OracleParameter(name, OracleDbType.Clob) { Value = string.IsNullOrEmpty(value) ? DBNull.Value : value };
        command.Parameters.Add(p);
    }
}
