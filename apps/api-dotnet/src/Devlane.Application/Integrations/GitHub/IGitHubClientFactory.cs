namespace Devlane.Application.Integrations.GitHub;

public interface IGitHubClientFactory
{
    /// <summary>Throws ArgumentException when the app id or private key is invalid.</summary>
    IGitHubClient Create(long appId, string privateKeyPem);
}
