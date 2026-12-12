using Devlane.Domain.Instance;

namespace Devlane.Application.Instance;

/// <summary>Persistence contract implemented by <c>InstanceAdminStore</c> in Devlane.Infrastructure.</summary>
public interface IInstanceAdminStore
{
    /// <summary>Kiểm tra người dùng có phải quản trị viên instance hay không.</summary>
    Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Lấy bản ghi quản trị viên instance của người dùng.</summary>
    Task<InstanceAdminRow?> GetByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Thêm một quản trị viên instance.</summary>
    Task<InstanceAdminRow> CreateAsync(Guid userId, int role, bool verified, CancellationToken ct = default);

    /// <summary>Liệt kê các quản trị viên instance kèm email và tên hiển thị.</summary>
    Task<IReadOnlyList<InstanceAdminRow>> ListAsync(CancellationToken ct = default);

    /// <summary>Soft-deletes unless it would remove the last active admin (rows locked FOR UPDATE).</summary>
    Task DeleteIfNotLastAsync(Guid id, CancellationToken ct = default);
}
