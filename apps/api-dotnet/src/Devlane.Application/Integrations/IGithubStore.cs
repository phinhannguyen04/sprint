using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>GithubStore</c> in Devlane.Infrastructure.</summary>
public interface IGithubStore
{
    /// <summary>Thêm một repository GitHub vào database.</summary>
    Task CreateRepoAsync(GithubRepositoryRow r, CancellationToken ct);

    /// <summary>Lấy repository GitHub theo id.</summary>
    Task<GithubRepositoryRow?> GetRepoAsync(Guid id, CancellationToken ct);

    /// <summary>Xoá mềm một repository GitHub.</summary>
    Task DeleteRepoAsync(Guid id, CancellationToken ct);

    /// <summary>Thêm liên kết đồng bộ giữa repository và project.</summary>
    Task CreateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct);

    /// <summary>Lấy liên kết đồng bộ của project.</summary>
    Task<GithubRepositorySyncRow?> GetSyncByProjectAsync(Guid projectId, CancellationToken ct);

    /// <summary>Liệt kê các liên kết đồng bộ trỏ tới một repository trong workspace.</summary>
    Task<IReadOnlyList<GithubRepositorySyncRow>> ListSyncsByGithubRepoAsync(Guid workspaceId, long repositoryId, CancellationToken ct);

    /// <summary>Lưu cấu hình của liên kết đồng bộ.</summary>
    Task UpdateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct);

    /// <summary>Xoá mềm một liên kết đồng bộ.</summary>
    Task DeleteSyncAsync(Guid id, CancellationToken ct);

    /// <summary>Liệt kê các liên kết GitHub của một issue.</summary>
    Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByIssueAsync(Guid issueId, CancellationToken ct);

    /// <summary>Liệt kê các liên kết theo pull request và loại.</summary>
    Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByPrAsync(Guid syncId, long repoIssueId, string kind, CancellationToken ct);

    /// <summary>Lấy một liên kết GitHub theo id.</summary>
    Task<GithubIssueSyncRow?> GetLinkAsync(Guid id, CancellationToken ct);

    /// <summary>Xoá mềm một liên kết GitHub.</summary>
    Task DeleteLinkAsync(Guid id, CancellationToken ct);

    /// <summary>Creates or refreshes the link for a (sync, repo_issue, issue, kind) tuple.</summary>
    Task<GithubIssueSyncRow> UpsertLinkAsync(GithubIssueSyncRow g, CancellationToken ct);

    /// <summary>Tổng hợp số pull request theo trạng thái cho từng issue.</summary>
    Task<Dictionary<Guid, IssueSummary>> SummaryForIssuesAsync(Guid projectId, IReadOnlyList<Guid> issueIds, CancellationToken ct);

    /// <summary>Kiểm tra sự kiện webhook đã được nhận trước đó hay chưa.</summary>
    Task<bool> EventExistsAsync(string deliveryId, CancellationToken ct);

    /// <summary>Returns false when the delivery id was already recorded (unique violation: concurrent duplicate).</summary>
    Task<bool> CreateEventAsync(Guid id, string deliveryId, string ev, string? action, long? installationId, string? repoFullName, string payloadJson, CancellationToken ct);

    /// <summary>Đánh dấu sự kiện webhook đã xử lý cùng kết quả.</summary>
    Task MarkEventProcessedAsync(Guid id, string status, string? error, CancellationToken ct);
}
