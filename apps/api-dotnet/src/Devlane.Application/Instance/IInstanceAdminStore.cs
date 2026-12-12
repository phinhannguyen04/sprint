using Devlane.Domain.Instance;

namespace Devlane.Application.Instance;

/// <summary>Persistence contract implemented by <c>InstanceAdminStore</c> in Devlane.Infrastructure.</summary>
public interface IInstanceAdminStore
{
    Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default);

    Task<InstanceAdminRow?> GetByUserIdAsync(Guid userId, CancellationToken ct = default);

    Task<InstanceAdminRow> CreateAsync(Guid userId, int role, bool verified, CancellationToken ct = default);

    Task<IReadOnlyList<InstanceAdminRow>> ListAsync(CancellationToken ct = default);

    /// <summary>Soft-deletes unless it would remove the last active admin (rows locked FOR UPDATE).</summary>
    Task DeleteIfNotLastAsync(Guid id, CancellationToken ct = default);
}
