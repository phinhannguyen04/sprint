namespace Devlane.Api.Contracts.Projects;

/// <summary>Body cập nhật mục yêu thích.</summary>
public sealed class UpdateFavoriteRequest
{
    public string? ParentId { get; init; }
    public string? Name { get; init; }
    public double? SortOrder { get; init; }
}
