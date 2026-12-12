namespace Devlane.Application.Integrations;

public sealed record IssueHandle(Guid Id, Guid ProjectId, Guid WorkspaceId);
