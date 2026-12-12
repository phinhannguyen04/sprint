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
    /// <summary>Chụp lại trạng thái hiện tại của issue để so sánh sau khi thay đổi.</summary>
    public Task<Issue?> SnapshotAsync(Guid issueId, CancellationToken ct) => issues.GetByIdAsync(issueId, ct);

    /// <summary>Chụp lại danh sách người nhận hiện tại của issue.</summary>
    public async Task<List<Guid>> SnapshotAssigneesAsync(Guid issueId, CancellationToken ct) => await issues.ListAssigneesForIssueAsync(issueId, ct);

    /// <summary>Xử lý tác động phụ khi tạo issue: đăng ký theo dõi, ghi hoạt động, thông báo và phát sự kiện.</summary>
    public async Task CreatedAsync(Guid issueId, Guid actor, IReadOnlyList<Guid> assignees, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(issueId, ct) is not { } issue)
        {
            return;
        }
        await Safe(async () =>
        {
            foreach (var u in assignees.Append(actor).Distinct())
            {
                await subs.SubscribeAsync(issue.Id, u, issue.ProjectId, issue.WorkspaceId, ct);
            }
        });
        await Emit(e => e.IssueCreatedAsync(issue, actor, ct));
        if (assignees.Count > 0)
        {
            await Emit(e => e.IssueAssignedAsync(issue, actor, assignees, ct));
        }
        await Emit(e => e.IssueWebhookAsync(issue, "created", ct));
    }

    /// <summary>Xử lý tác động phụ khi cập nhật issue: ghi lại các thay đổi, thông báo và phát sự kiện.</summary>
    public async Task UpdatedAsync(Issue before, Guid actor, IReadOnlyList<Guid>? newAssignees, IReadOnlyList<Guid> oldAssignees, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(before.Id, ct) is not { } issue)
        {
            return;
        }
        foreach (var (field, oldV, newV) in new[] { ("name", before.Name, issue.Name), ("priority", before.Priority ?? "", issue.Priority ?? "") })
        {
            if (oldV == newV)
            {
                continue;
            }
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
            foreach (var id in added)
            {
                await issueService.RecordActivityAsync(issue, actor, "assignees_added", "", id.ToString(), ct);
            }
            foreach (var id in oldAssignees.Except(newAssignees))
            {
                await issueService.RecordActivityAsync(issue, actor, "assignees_removed", id.ToString(), "", ct);
            }
            if (added.Count > 0)
            {
                await Emit(e => e.IssueAssignedAsync(issue, actor, added, ct));
            }
        }
        await Emit(e => e.IssueWebhookAsync(issue, "updated", ct));
    }

    /// <summary>Phát sự kiện và webhook khi issue bị xoá.</summary>
    public async Task DeletedAsync(Issue issue, CancellationToken ct)
    {
        await Emit(e => e.IssueDeletedAsync(issue.Id, ct));
        await Emit(e => e.IssueWebhookAsync(issue, "deleted", ct));
    }

    /// <summary>Báo cho các thành viên project khi một vòng poker bắt đầu.</summary>
    public async Task PokerStartedAsync(Guid issueId, Guid actor, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(issueId, ct) is not { } issue)
        {
            return;
        }
        var members = (await projects.ListMembersAsync(issue.ProjectId, ct)).Select(m => m.MemberId).OfType<Guid>().ToList();
        await Emit(e => e.IssuePokerStartedAsync(issue, actor, members, ct));
    }

    /// <summary>Ghi hoạt động khi điểm ước lượng được chốt qua poker.</summary>
    public async Task PokerFinalizedAsync(Guid issueId, Guid actor, string value, CancellationToken ct)
    {
        if (await issues.GetByIdAsync(issueId, ct) is { } issue)
        {
            await issueService.RecordActivityAsync(issue, actor, "estimate_point", "", value, ct);
        }
    }

    /// <summary>Gọi một hàm trên mọi bộ nhận sự kiện, lỗi của từng bộ được cô lập.</summary>
    private Task Emit(Func<IIssueEvents, Task> f) => Task.WhenAll(events.Select(e => Safe(() => f(e))));

    /// <summary>Chạy một tác vụ phụ, chỉ ghi log cảnh báo nếu thất bại.</summary>
    private async Task Safe(Func<Task> f)
    {
        try
        {
            await f();
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "issue side effect failed");
        }
    }
}
