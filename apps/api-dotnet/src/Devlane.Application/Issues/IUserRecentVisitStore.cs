using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>UserRecentVisitStore</c> in Devlane.Infrastructure.</summary>
public interface IUserRecentVisitStore
{
    /// <summary>Liệt kê các mục người dùng truy cập gần đây.</summary>
    Task<List<UserRecentVisit>> ListAsync(Guid workspaceId, Guid userId, int limit, CancellationToken ct = default);

    /// <summary>Thêm mới hoặc cập nhật thời điểm truy cập một mục.</summary>
    Task UpsertAsync(Guid workspaceId, Guid userId, string entityName, Guid? entityId, Guid? projectId, CancellationToken ct = default);

    /// <summary>Lấy workspace và tên của một trang (page) theo id.</summary>
    Task<(Guid WorkspaceId, string Name)?> GetPageAsync(Guid id, CancellationToken ct);
}
