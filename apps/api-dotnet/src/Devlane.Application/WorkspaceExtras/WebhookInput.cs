namespace Devlane.Application.WorkspaceExtras;

public sealed record WebhookInput(string? Url, bool? IsActive, bool? Project, bool? Issue, bool? Module, bool? Cycle, bool? IssueComment);
