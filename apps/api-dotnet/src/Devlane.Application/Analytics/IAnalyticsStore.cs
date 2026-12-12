namespace Devlane.Application.Analytics;

/// <summary>Persistence contract implemented by <c>AnalyticsStore</c> in Devlane.Infrastructure.</summary>
public interface IAnalyticsStore
{
    /// <summary>Tính số liệu thống kê issue trong phạm vi workspace hoặc một project.</summary>
    Task<AnalyticsResult> GetAsync(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll, CancellationToken ct);

    /// <summary>Truy vấn danh sách issue kèm trạng thái, người nhận và nhãn để xuất file.</summary>
    Task<List<ExportRow>> ExportAsync(Guid workspaceId, Guid? projectId, Guid userId, bool seeAll, CancellationToken ct);
}
