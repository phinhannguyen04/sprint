using Devlane.Domain.CyclesModules;

namespace Devlane.Application.CyclesModules;

/// <summary>Persistence contract implemented by <c>CycleStore</c> in Devlane.Infrastructure.</summary>
public interface ICycleStore
{
    /// <summary>Thêm một cycle mới vào database.</summary>
    Task CreateAsync(Cycle cy, CancellationToken ct = default);

    /// <summary>Lấy cycle theo id, bỏ qua bản ghi đã xoá.</summary>
    Task<Cycle?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê cycle của project theo thứ tự sắp xếp.</summary>
    Task<IReadOnlyList<Cycle>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Lưu các thay đổi của cycle.</summary>
    Task UpdateAsync(Cycle cy, CancellationToken ct = default);

    /// <summary>Xoá mềm một cycle.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Gán issue vào cycle.</summary>
    Task AddCycleIssueAsync(Guid cycleId, Guid issueId, Guid projectId, Guid workspaceId, Guid? by, CancellationToken ct = default);

    /// <summary>Gỡ issue khỏi cycle bằng cách xoá mềm liên kết.</summary>
    Task RemoveCycleIssueAsync(Guid cycleId, Guid issueId, CancellationToken ct = default);

    /// <summary>Liệt kê id các issue đang thuộc cycle.</summary>
    Task<List<Guid>> ListCycleIssueIdsAsync(Guid cycleId, CancellationToken ct = default);

    /// <summary>Moves every incomplete issue (backlog/unstarted/started or no state) from the source cycle to the target, atomically.</summary>
    Task<int> TransferIncompleteAsync(Guid sourceId, Cycle target, Guid userId, CancellationToken ct = default);

    /// <summary>Đếm số issue của từng cycle trong project.</summary>
    Task<Dictionary<Guid, int>> CountByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Đếm số issue của một cycle.</summary>
    Task<int> CountAsync(Guid cycleId, CancellationToken ct = default);

    /// <summary>Đếm issue của cycle theo nhóm trạng thái.</summary>
    Task<Dictionary<string, int>> StateDistributionAsync(Guid cycleId, CancellationToken ct = default);

    /// <summary>Đếm issue theo nhóm trạng thái cho mọi cycle của project.</summary>
    Task<Dictionary<Guid, Dictionary<string, int>>> DistributionByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>date -> number of issues in a "completed" state group last updated that day.</summary>
    Task<SortedDictionary<string, int>> CompletionChartAsync(Guid cycleId, CancellationToken ct = default);

    /// <summary>Lấy id project của một issue, null nếu issue không tồn tại.</summary>
    Task<Guid?> IssueProjectAsync(Guid issueId, CancellationToken ct = default);
}
