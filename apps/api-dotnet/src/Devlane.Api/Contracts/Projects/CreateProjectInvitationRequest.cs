namespace Devlane.Api.Contracts.Projects;

/// <summary>Body mời vào project.</summary>
public sealed class CreateProjectInvitationRequest
{
    public string? Email { get; init; }
    public short? Role { get; init; }
}
