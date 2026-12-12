namespace Devlane.Application.Integrations.GitHub;

public interface IGitHubClient
{
    void InvalidateInstallation(long installationId);
    Task<(List<GhRepository> Repos, int Total)> ListInstallationRepositoriesAsync(long installationId, int page, int perPage, CancellationToken ct);
    Task<GhInstallation> GetInstallationAsync(long installationId, CancellationToken ct);
    Task<GhPullRequest> GetPullRequestAsync(long installationId, string owner, string repo, int number, CancellationToken ct);
}
