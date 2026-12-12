namespace Devlane.Api.Contracts.WorkspaceExtras;

/// <summary>Body tạo API token.</summary>
public sealed record CreateApiTokenRequest(string? Label, string? Description, string? ExpiresIn, string? ExpiredAt);
