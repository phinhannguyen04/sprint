namespace Devlane.Api.Contracts.Projects;

/// <summary>Body tạo trạng thái.</summary>
public sealed class CreateStateRequest
{
    public string? Name { get; init; }
    public string? Color { get; init; }
    public string? Group { get; init; }
}
