using Devlane.Application.Issues;
using Devlane.Application.Webhooks;
using Devlane.Domain.Issues;

namespace Devlane.Application.Integrations;

/// <summary>Fires the "issue" webhook event (Go: IssueService.dispatchIssueWebhook) when the Issues feature raises IssueWebhookAsync.</summary>
public sealed class IssueWebhookBridge(IWebhookPublisher publisher) : IIssueEvents
{
    /// <inheritdoc />
    public Task IssueWebhookAsync(Issue issue, string action, CancellationToken ct) =>
        publisher.DispatchAsync(issue.WorkspaceId, "issue", new Dictionary<string, object?>
        {
            ["action"] = action,
            ["event"] = "issue",
            ["workspace_id"] = issue.WorkspaceId.ToString(),
            ["project_id"] = issue.ProjectId.ToString(),
            ["data"] = issue.ToJson(),
        }, ct);
}
