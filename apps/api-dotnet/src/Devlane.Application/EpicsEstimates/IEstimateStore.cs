using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>EstimateStore</c> in Devlane.Infrastructure.</summary>
public interface IEstimateStore
{
    /// <summary>Thêm một bộ ước lượng mới.</summary>
    Task CreateAsync(Estimate e, CancellationToken ct);

    /// <summary>Lấy bộ ước lượng theo id.</summary>
    Task<Estimate?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Liệt kê các bộ ước lượng của project.</summary>
    Task<List<Estimate>> ListByProjectAsync(Guid projectId, CancellationToken ct);

    /// <summary>Lưu thay đổi của bộ ước lượng.</summary>
    Task UpdateAsync(Estimate e, CancellationToken ct);

    /// <summary>Xoá mềm bộ ước lượng cùng các điểm của nó.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct);

    /// <summary>Liệt kê các điểm của một bộ ước lượng theo thứ tự.</summary>
    Task<List<EstimatePoint>> ListPointsAsync(Guid estimateId, CancellationToken ct);

    /// <summary>Thay toàn bộ điểm của bộ ước lượng trong một transaction.</summary>
    Task ReplacePointsAsync(Estimate e, IEnumerable<EstimatePointInput> points, Guid userId, CancellationToken ct);

    /// <summary>Bỏ cờ "dùng gần nhất" của mọi bộ ước lượng trong project, trừ bộ được giữ lại.</summary>
    Task ClearLastUsedExceptAsync(Guid projectId, Guid keepId, CancellationToken ct);
}
