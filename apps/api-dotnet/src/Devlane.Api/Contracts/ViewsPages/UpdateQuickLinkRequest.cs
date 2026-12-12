namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body cập nhật liên kết nhanh.</summary>
public sealed class UpdateQuickLinkRequest
{
    public string? Title { get; init; }
    public string? Url { get; init; }
}
