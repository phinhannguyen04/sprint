using System.Reflection;
using Dapper;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence;

/// <summary>
/// Equivalent of golang-migrate. Applies embedded Migrations/NNNNNN_name.up.sql in order and records them in
/// schema_migrations. Statements inside a script are separated by a line containing only "/".
/// (DbUp has no maintained Oracle provider for ODP.NET Core, so this stays small and explicit.)
/// </summary>
public static class Migrator
{
    /// <summary>Chạy các migration chưa áp dụng khi khởi động.</summary>
    public static async Task RunAsync(string connectionString, ILogger log)
    {
        await using var conn = new OracleConnection(connectionString);
        await conn.OpenAsync();

        var exists = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM user_tables WHERE table_name = 'SCHEMA_MIGRATIONS'");
        if (exists == 0)
        {
            await conn.ExecuteAsync("CREATE TABLE schema_migrations (version VARCHAR2(64) PRIMARY KEY, applied_at TIMESTAMP DEFAULT SYSTIMESTAMP NOT NULL)");
        }

        var applied = (await conn.QueryAsync<string>("SELECT version FROM schema_migrations")).ToHashSet();
        var asm = Assembly.GetExecutingAssembly();
        var scripts = asm.GetManifestResourceNames()
            .Where(n => n.EndsWith(".up.sql", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.Ordinal);

        foreach (var res in scripts)
        {
            var version = Path.GetFileName(res.Replace(".up.sql", "")).Split('.').Last();
            if (applied.Contains(version))
            {
                continue;
            }

            using var reader = new StreamReader(asm.GetManifestResourceStream(res)!);
            var sql = await reader.ReadToEndAsync();
            var statements = System.Text.RegularExpressions.Regex
                .Split(sql, @"^\s*/\s*$", System.Text.RegularExpressions.RegexOptions.Multiline)
                .Select(s => s.Trim()).Where(s => s.Length > 0);

            foreach (var stmt in statements)
            {
                await conn.ExecuteAsync(stmt);
            }
            await conn.ExecuteAsync("INSERT INTO schema_migrations (version) VALUES (:v)", new { v = version });
            log.LogInformation("migration applied: {Version}", version);
        }
    }
}
