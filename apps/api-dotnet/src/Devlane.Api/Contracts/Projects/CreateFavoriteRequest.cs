namespace Devlane.Api.Contracts.Projects;

/// <summary>Body tạo mục yêu thích.</summary>
public sealed class CreateFavoriteRequest
{
    public bool? IsFolder { get; init; }
    public string? Name { get; init; }
    public string? EntityId { get; init; }
    public string? ProjectId { get; init; }
    public string? EntityType { get; init; }
}
