using Devlane.Application.Integrations.GitHub;

namespace Devlane.Infrastructure.Integrations;

public sealed class GitHubClientFactory : IGitHubClientFactory
{
    /// <inheritdoc />
    public IGitHubClient Create(long appId, string privateKeyPem) => new GitHubClient(GitHubAppAuth.Create(appId, privateKeyPem));
}
