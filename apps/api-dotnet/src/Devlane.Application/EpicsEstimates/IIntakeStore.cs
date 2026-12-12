using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

/// <summary>Persistence contract implemented by <c>IntakeStore</c> in Devlane.Infrastructure.</summary>
public interface IIntakeStore
{
    /// <summary>Lấy hộp tiếp nhận (intake) mặc định của project, tạo mới nếu chưa có.</summary>
    Task<Guid> GetOrCreateDefaultAsync(Guid projectId, Guid workspaceId, Guid userId, CancellationToken ct);

    /// <summary>Đưa các issue nháp chưa có trong intake vào hộp tiếp nhận.</summary>
    Task BackfillDraftIssuesAsync(Guid intakeId, Guid projectId, Guid workspaceId, CancellationToken ct);

    /// <summary>Đưa các mục đã hết hạn tạm hoãn trở lại trạng thái chờ duyệt.</summary>
    Task WakeSnoozedAsync(Guid projectId, CancellationToken ct);

    /// <summary>Liệt kê các mục intake của project, có thể lọc theo trạng thái.</summary>
    Task<List<IntakeRow>> ListAsync(Guid projectId, int[]? statuses, CancellationToken ct);

    /// <summary>Lấy một mục intake theo id.</summary>
    Task<IntakeRow?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Đếm số mục intake đang chờ xử lý, gồm cả mục đã hết hạn tạm hoãn.</summary>
    Task<long> CountPendingAsync(Guid projectId, CancellationToken ct);

    /// <summary>Atomically clears the work item's draft flag and marks the intake item accepted. Returns false if either row vanished.</summary>
    Task<bool> AcceptAsync(Guid itemId, Guid issueId, Guid userId, CancellationToken ct);

    /// <summary>Đổi trạng thái của một mục intake, kèm hạn tạm hoãn hoặc issue bị trùng.</summary>
    Task SetStatusAsync(Guid id, int status, DateTime? snoozedTill, Guid? duplicateTo, Guid userId, CancellationToken ct);

    /// <summary>Lấy thông tin tóm tắt của các issue theo danh sách id.</summary>
    Task<Dictionary<Guid, IntakeIssueSummary>> IssueSummariesAsync(IEnumerable<Guid> ids, CancellationToken ct);

    /// <summary>Kiểm tra issue có thuộc project hay không.</summary>
    Task<bool> IssueInProjectAsync(Guid issueId, Guid projectId, CancellationToken ct);
}
