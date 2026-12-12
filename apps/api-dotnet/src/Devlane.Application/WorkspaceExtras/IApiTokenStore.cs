using Devlane.Domain.Users;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>Persistence contract implemented by <c>ApiTokenStore</c> in Devlane.Infrastructure.</summary>
public interface IApiTokenStore
{
    /// <summary>Sinh và lưu một API token mới, trả về chuỗi token gốc một lần.</summary>
    Task<string> CreateAsync(Guid userId, Guid? workspaceId, string label, string? description, DateTime? expiredAt, CancellationToken ct);

    /// <summary>Liệt kê token của người dùng.</summary>
    Task<IReadOnlyList<ApiToken>> ListByUserAsync(Guid userId, CancellationToken ct);

    /// <summary>Liệt kê token của workspace.</summary>
    Task<IReadOnlyList<ApiToken>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct);

    /// <summary>Xoá token của người dùng.</summary>
    Task<bool> DeleteAsync(Guid tokenId, Guid userId, CancellationToken ct);

    /// <summary>Xoá token của workspace.</summary>
    Task<bool> DeleteByWorkspaceAsync(Guid tokenId, Guid workspaceId, CancellationToken ct);

    /// <summary>Lấy token còn hiệu lực theo chuỗi băm.</summary>
    Task<ApiToken?> GetActiveByHashAsync(string hash, CancellationToken ct);

    /// <summary>Cập nhật thời điểm dùng token gần nhất.</summary>
    Task UpdateLastUsedAsync(Guid id, CancellationToken ct);
}
