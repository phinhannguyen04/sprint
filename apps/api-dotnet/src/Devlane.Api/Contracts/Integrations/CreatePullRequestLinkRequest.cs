namespace Devlane.Api.Contracts.Integrations;

/// <summary>Body gắn pull request vào issue.</summary>
public sealed class CreatePullRequestLinkRequest
{
    public string? Url { get; init; }
}
