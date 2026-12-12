using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>
/// Optional fan-out hooks for other features (notifications, webhooks, realtime). Register any number of implementations
/// (services.AddSingleton&lt;IIssueEvents, MyImpl&gt;()); all methods default to no-ops and failures are swallowed so they never fail the
/// user's action (same best-effort semantics as the Go notification/webhook services).
/// </summary>
public interface IIssueEvents
{
    Task IssueCreatedAsync(Issue issue, Guid actor, CancellationToken ct) => Task.CompletedTask;
    Task IssueFieldChangedAsync(Issue issue, Guid actor, string field, string oldValue, string newValue, CancellationToken ct) => Task.CompletedTask;
    Task IssueStateChangedAsync(Issue issue, Guid actor, Guid? prevState, Guid? newState, CancellationToken ct) => Task.CompletedTask;
    Task IssueAssignedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> assignees, CancellationToken ct) => Task.CompletedTask;
    Task IssueMentionedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> mentioned, string where, CancellationToken ct) => Task.CompletedTask;
    Task IssueCommentedAsync(Issue issue, Guid actor, string comment, IReadOnlyList<Guid> mentioned, CancellationToken ct) => Task.CompletedTask;
    Task IssueDeletedAsync(Guid issueId, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Planning poker round started: receivers are the project members asked to estimate.</summary>
    Task IssuePokerStartedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> receivers, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Webhook event "issue" with action created|updated|deleted (not raised for drafts).</summary>
    Task IssueWebhookAsync(Issue issue, string action, CancellationToken ct) => Task.CompletedTask;
}
