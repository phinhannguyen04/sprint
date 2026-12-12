namespace Devlane.Api.Contracts.WorkspaceExtras;

/// <summary>Body mời thành viên vào workspace.</summary>
public sealed record CreateWorkspaceInvitationRequest(string? Email, short? Role);
