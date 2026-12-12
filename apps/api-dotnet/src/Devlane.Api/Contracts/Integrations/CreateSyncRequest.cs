namespace Devlane.Api.Contracts.Integrations;

/// <summary>Body liên kết repository GitHub.</summary>
public sealed class CreateSyncRequest
{
    public long? GithubRepositoryId { get; init; }
    public string? Owner { get; init; }
    public string? Name { get; init; }
    public string? Url { get; init; }
}
