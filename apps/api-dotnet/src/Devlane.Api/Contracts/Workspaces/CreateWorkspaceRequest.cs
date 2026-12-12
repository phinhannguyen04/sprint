namespace Devlane.Api.Contracts.Workspaces;

public sealed record CreateWorkspaceRequest(string? Name, string? Slug, string? OrganizationSize);
