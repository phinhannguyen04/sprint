namespace Devlane.Api.Contracts.ViewsPages;

/// <summary>Body tạo trang.</summary>
public sealed class CreatePageRequest
{
    public string? Name { get; init; }
    public string? DescriptionHtml { get; init; }
    public string? ProjectId { get; init; }
    public string? ParentId { get; init; }
    public short? Access { get; init; }
}
