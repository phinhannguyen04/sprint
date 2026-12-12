using System.Text.Json.Nodes;
using Dapper;
using Devlane.Application.Instance;

namespace Devlane.Infrastructure.Persistence.Instance;

/// <summary>Port of store.InstanceSettingStore. Values are JSON objects held in a CLOB.</summary>
public sealed class InstanceSettingStore(IDbConnectionFactory db) : IInstanceSettingStore
{
    /// <inheritdoc />
    public async Task<JsonObject?> GetAsync(string key, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var s = await c.QuerySingleOrDefaultAsync<string>(
            "SELECT setting_value FROM instance_settings WHERE setting_key = :k", new { k = key });
        return Parse(s);
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, JsonObject>> GetAllAsync(CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var rows = await c.QueryAsync<SettingRow>("SELECT setting_key AS k, setting_value AS v FROM instance_settings");
        return rows.ToDictionary(r => r.K, r => Parse(r.V) ?? new JsonObject());
    }

    /// <inheritdoc />
    public async Task UpsertAsync(string key, JsonObject value, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var json = value.ToJsonString();
        var n = await c.ExecuteAsync(
            "UPDATE instance_settings SET setting_value = :v, updated_at = :now WHERE setting_key = :k",
            new { v = json, now = DateTime.UtcNow, k = key });
        if (n == 0)
        {
            await c.ExecuteAsync("INSERT INTO instance_settings (setting_key, setting_value) VALUES (:k, :v)", new { k = key, v = json });
        }
    }

    /// <summary>Phân tích chuỗi JSON thành object, null nếu không hợp lệ.</summary>
    private static JsonObject? Parse(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return null;
        }
        try
        {
            return JsonNode.Parse(s) as JsonObject;
        }
        catch
        {
            return null;
        }
    }
}
