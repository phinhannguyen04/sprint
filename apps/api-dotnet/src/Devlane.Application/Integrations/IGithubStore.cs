using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>GithubStore</c> in Devlane.Infrastructure.</summary>
public interface IGithubStore
{
    Task CreateRepoAsync(GithubRepositoryRow r, CancellationToken ct);

    Task<GithubRepositoryRow?> GetRepoAsync(Guid id, CancellationToken ct);

    Task DeleteRepoAsync(Guid id, CancellationToken ct);

    Task CreateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct);

    Task<GithubRepositorySyncRow?> GetSyncByProjectAsync(Guid projectId, CancellationToken ct);

    Task<IReadOnlyList<GithubRepositorySyncRow>> ListSyncsByGithubRepoAsync(Guid workspaceId, long repositoryId, CancellationToken ct);

    Task UpdateSyncAsync(GithubRepositorySyncRow s, CancellationToken ct);

    Task DeleteSyncAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByIssueAsync(Guid issueId, CancellationToken ct);

    Task<IReadOnlyList<GithubIssueSyncRow>> ListLinksByPrAsync(Guid syncId, long repoIssueId, string kind, CancellationToken ct);

    Task<GithubIssueSyncRow?> GetLinkAsync(Guid id, CancellationToken ct);

    Task DeleteLinkAsync(Guid id, CancellationToken ct);

    /// <summary>Creates or refreshes the link for a (sync, repo_issue, issue, kind) tuple.</summary>
    Task<GithubIssueSyncRow> UpsertLinkAsync(GithubIssueSyncRow g, CancellationToken ct);

    Task<Dictionary<Guid, IssueSummary>> SummaryForIssuesAsync(Guid projectId, IReadOnlyList<Guid> issueIds, CancellationToken ct);

    Task<bool> EventExistsAsync(string deliveryId, CancellationToken ct);

    /// <summary>Returns false when the delivery id was already recorded (unique violation: concurrent duplicate).</summary>
    Task<bool> CreateEventAsync(Guid id, string deliveryId, string ev, string? action, long? installationId, string? repoFullName, string payloadJson, CancellationToken ct);

    Task MarkEventProcessedAsync(Guid id, string status, string? error, CancellationToken ct);
}
