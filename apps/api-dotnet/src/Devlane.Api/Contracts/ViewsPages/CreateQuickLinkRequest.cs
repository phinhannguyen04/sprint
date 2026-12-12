namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body tạo liên kết nhanh.</summary>
public sealed class CreateQuickLinkRequest
{
    public string? Title { get; init; }
    public string? Url { get; init; }
    public string? ProjectId { get; init; }
}
