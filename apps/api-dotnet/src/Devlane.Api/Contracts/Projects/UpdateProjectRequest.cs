namespace Devlane.Api.Contracts.Projects;

/// <summary>Body cập nhật project.</summary>
public sealed class UpdateProjectRequest : CreateProjectRequest
{
    public int? ArchiveIn { get; init; }
    public int? CloseIn { get; init; }
}
