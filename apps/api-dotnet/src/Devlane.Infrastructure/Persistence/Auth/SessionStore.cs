using System.Text.Json;
using Dapper;
using Devlane.Application.Auth;

namespace Devlane.Infrastructure.Persistence.Auth;

/// <summary>Sessions use the same JSON shape as the Go service ({"user_id": "..."}) so both backends can share a table.</summary>
public sealed class SessionStore(IDbConnectionFactory db) : ISessionStore
{

    /// <inheritdoc />
    public async Task CreateAsync(string key, Guid userId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            "INSERT INTO sessions (session_key, session_data, expire_date) VALUES (:key, :data, :exp)",
            new { key, data = JsonSerializer.Serialize(new { user_id = userId }), exp = DateTime.UtcNow.AddDays(SessionPolicy.ExpireDays) });
    }

    /// <inheritdoc />
    public async Task<Guid?> GetUserIdAsync(string key, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var data = await c.QuerySingleOrDefaultAsync<string>(
            "SELECT session_data FROM sessions WHERE session_key = :key AND expire_date > :now",
            new { key, now = DateTime.UtcNow });
        if (data is null)
        {
            return null;
        }
        using var doc = JsonDocument.Parse(data);
        return doc.RootElement.TryGetProperty("user_id", out var v) && Guid.TryParse(v.GetString(), out var id) ? id : null;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM sessions WHERE session_key = :key", new { key });
    }
}
