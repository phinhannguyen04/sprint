namespace Devlane.Application.Integrations.GitHub;

public interface IGitHubClient
{
    /// <summary>Xoá token đã cache của một installation GitHub.</summary>
    void InvalidateInstallation(long installationId);
    /// <summary>Liệt kê các repository mà installation được truy cập, có phân trang.</summary>
    Task<(List<GhRepository> Repos, int Total)> ListInstallationRepositoriesAsync(long installationId, int page, int perPage, CancellationToken ct);
    /// <summary>Lấy thông tin một installation của GitHub App.</summary>
    Task<GhInstallation> GetInstallationAsync(long installationId, CancellationToken ct);
    /// <summary>Lấy thông tin một pull request từ GitHub.</summary>
    Task<GhPullRequest> GetPullRequestAsync(long installationId, string owner, string repo, int number, CancellationToken ct);
}
