namespace Devlane.Api.Contracts.Instance;

public sealed record CreateUserRequest(string? Email, string? FirstName, string? LastName, string? WorkspaceSlug, int? Role);
