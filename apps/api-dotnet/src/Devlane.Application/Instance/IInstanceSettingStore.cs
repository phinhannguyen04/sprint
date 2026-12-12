using System.Text.Json.Nodes;

namespace Devlane.Application.Instance;

/// <summary>Persistence contract implemented by <c>InstanceSettingStore</c> in Devlane.Infrastructure.</summary>
public interface IInstanceSettingStore
{
    /// <summary>Đọc một nhóm cài đặt instance theo khoá.</summary>
    Task<JsonObject?> GetAsync(string key, CancellationToken ct = default);

    /// <summary>Đọc toàn bộ cài đặt instance.</summary>
    Task<Dictionary<string, JsonObject>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Tạo hoặc cập nhật một nhóm cài đặt instance.</summary>
    Task UpsertAsync(string key, JsonObject value, CancellationToken ct = default);
}
