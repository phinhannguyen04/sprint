using System.Text.Json.Nodes;

namespace Devlane.Application.Instance;

/// <summary>Persistence contract implemented by <c>InstanceSettingStore</c> in Devlane.Infrastructure.</summary>
public interface IInstanceSettingStore
{
    Task<JsonObject?> GetAsync(string key, CancellationToken ct = default);

    Task<Dictionary<string, JsonObject>> GetAllAsync(CancellationToken ct = default);

    Task UpsertAsync(string key, JsonObject value, CancellationToken ct = default);
}
