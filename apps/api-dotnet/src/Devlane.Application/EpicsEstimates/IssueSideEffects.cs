using Devlane.Application.Issues;
using Devlane.Application.Projects;
using Devlane.Domain.Issues;

namespace Devlane.Application.EpicsEstimates;

/// <summary>
/// Epics and poker write the issues table through their own store; this replays the side effects Go gets from going through the issue
/// service (activity rows, auto-subscribe, notifications, webhooks). Best effort: failures are logged and never fail the request.
/// </summary>
public sealed class IssueSideEffects(
    IIssueStore issues, IssueService issueService, IIssueSubscriberStore subs, IProjectStore projects,
    IEnumerable<IIssueEvents> events, ILogger<IssueSideEffects> log)
{
    public Task<Issue?> SnapshotAsync(Guid issueId, CancellationToken ct) => issues.GetByIdAsync(issueId, ct);

    public async Task<List<Guid>> SnapshotAssigneesAsync(Guid issueId, CancellationToken ct) => await issues.ListAssigneesForIssueAsync(issueId, ct);

    public async Task CreatedAsync(Guid issueId, Guid actor, IReadOnlyList<Guid> assignees, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(issueId, ct) is not { } issue) return;
        await Safe(async () =>
        {
            foreach (var u in assignees.Append(actor).Distinct())
                await subs.SubscribeAsync(issue.Id, u, issue.ProjectId, issue.WorkspaceId, ct);
        });
        await Emit(e => e.IssueCreatedAsync(issue, actor, ct));
        if (assignees.Count > 0) await Emit(e => e.IssueAssignedAsync(issue, actor, assignees, ct));
        await Emit(e => e.IssueWebhookAsync(issue, "created", ct));
    }

    public async Task UpdatedAsync(Issue before, Guid actor, IReadOnlyList<Guid>? newAssignees, IReadOnlyList<Guid> oldAssignees, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(before.Id, ct) is not { } issue) return;
        foreach (var (field, oldV, newV) in new[] { ("name", before.Name, issue.Name), ("priority", before.Priority ?? "", issue.Priority ?? "") })
        {
            if (oldV == newV) continue;
            await issueService.RecordActivityAsync(issue, actor, field, oldV, newV, ct);
            await Emit(e => e.IssueFieldChangedAsync(issue, actor, field, oldV, newV, ct));
        }
        if (before.StateId != issue.StateId)
        {
            await issueService.RecordActivityAsync(issue, actor, "state", before.StateId?.ToString() ?? "", issue.StateId?.ToString() ?? "", ct);
            await Emit(e => e.IssueStateChangedAsync(issue, actor, before.StateId, issue.StateId, ct));
        }
        if (newAssignees is not null)
        {
            var added = newAssignees.Except(oldAssignees).ToList();
            foreach (var id in added) await issueService.RecordActivityAsync(issue, actor, "assignees_added", "", id.ToString(), ct);
            foreach (var id in oldAssignees.Except(newAssignees)) await issueService.RecordActivityAsync(issue, actor, "assignees_removed", id.ToString(), "", ct);
            if (added.Count > 0) await Emit(e => e.IssueAssignedAsync(issue, actor, added, ct));
        }
        await Emit(e => e.IssueWebhookAsync(issue, "updated", ct));
    }

    public async Task DeletedAsync(Issue issue, CancellationToken ct)
    {
        await Emit(e => e.IssueDeletedAsync(issue.Id, ct));
        await Emit(e => e.IssueWebhookAsync(issue, "deleted", ct));
    }

    public async Task PokerStartedAsync(Guid issueId, Guid actor, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(issueId, ct) is not { } issue) return;
        var members = (await projects.ListMembersAsync(issue.ProjectId, ct)).Select(m => m.MemberId).OfType<Guid>().ToList();
        await Emit(e => e.IssuePokerStartedAsync(issue, actor, members, ct));
    }

    public async Task PokerFinalizedAsync(Guid issueId, Guid actor, string value, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(issueId, ct) is { } issue)
            await issueService.RecordActivityAsync(issue, actor, "estimate_point", "", value, ct);
    }

    private Task Emit(Func<IIssueEvents, Task> f) => Task.WhenAll(events.Select(e => Safe(() => f(e))));

    private async Task Safe(Func<Task> f)
    {
        try { await f(); }
        catch (Exception ex) { log.LogWarning(ex, "issue side effect failed"); }
    }
}
