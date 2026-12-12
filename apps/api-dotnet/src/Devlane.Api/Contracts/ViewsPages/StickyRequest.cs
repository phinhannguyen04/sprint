namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body tạo hoặc cập nhật sticky.</summary>
public sealed class StickyRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Color { get; init; }
}
