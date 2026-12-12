namespace Devlane.Api.Contracts.Issues;

/// <summary>Body thêm liên kết vào issue.</summary>
public sealed class CreateIssueLinkRequest
{
    public string? Title { get; init; }
    public string? Url { get; init; }
}
