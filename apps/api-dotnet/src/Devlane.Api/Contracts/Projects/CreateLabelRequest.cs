namespace Devlane.Api.Contracts.Projects;

/// <summary>Body tạo nhãn.</summary>
public sealed class CreateLabelRequest
{
    public string? Name { get; init; }
    public string? Color { get; init; }
}
