namespace Devlane.Api.Contracts.Workspaces;

public sealed record UpdateWorkspaceRequest(string? Name, string? Slug, string? Logo);
