using Devlane.Application.Projects;
using Devlane.Domain.Common;
using Devlane.Domain.EpicsEstimates;

namespace Devlane.Application.EpicsEstimates;

public sealed class IntakeService(ProjectService projects, IIntakeStore store)
{
    public const string NeedSnooze = "snooze requires a future date";
    public const string NeedDup = "duplicate requires a target work item";
    public const string BadDuplicate = "duplicate target must be a work item in this project";
    private static EeException NotFound => new(404, "Not found");

    private async Task<Guid> PrepareAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var intake = await store.GetOrCreateDefaultAsync(projectId, a.Workspace.Id, uid, ct);
        await store.BackfillDraftIssuesAsync(intake, projectId, a.Workspace.Id, ct);
        await store.WakeSnoozedAsync(projectId, ct);
        return intake;
    }

    public async Task<List<Dictionary<string, object?>>> ListAsync(string slug, Guid projectId, Guid uid, int[]? statuses, CancellationToken ct)
    {
        await PrepareAsync(slug, projectId, uid, ct);
        var rows = await store.ListAsync(projectId, statuses, ct);
        var sums = await store.IssueSummariesAsync(rows.Select(r => r.IssueId), ct);
        var outp = new List<Dictionary<string, object?>>();
        foreach (var r in rows)
        {
            if (!sums.TryGetValue(r.IssueId, out var s)) continue; // issue hard-deleted out from under the row
            var d = r.ToJson();
            d["issue"] = new Dictionary<string, object?>
            {
                ["id"] = s.Id,
                ["name"] = s.Name,
                ["sequence_id"] = s.SequenceId,
                ["priority"] = s.Priority ?? "",
                ["created_at"] = EpicJson.U(s.CreatedAt),
            };
            outp.Add(d);
        }
        return outp;
    }

    public async Task<long> PendingCountAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await PrepareAsync(slug, projectId, uid, ct);
        return await store.CountPendingAsync(projectId, ct);
    }

    private async Task<IntakeRow> ItemAsync(string slug, Guid projectId, Guid itemId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var it = await store.GetAsync(itemId, ct);
        if (it is null || it.ProjectId != projectId) throw NotFound;
        return it;
    }

    public async Task AcceptAsync(string slug, Guid projectId, Guid itemId, Guid uid, CancellationToken ct)
    {
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        if (!await store.AcceptAsync(it.Id, it.IssueId, uid, ct)) throw new EeException(500, "Intake request failed");
    }

    public async Task DeclineAsync(string slug, Guid projectId, Guid itemId, Guid uid, CancellationToken ct)
    {
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStatus.Declined, null, null, uid, ct);
    }

    public async Task SnoozeAsync(string slug, Guid projectId, Guid itemId, Guid uid, DateTime till, CancellationToken ct)
    {
        if (till <= DateTime.UtcNow) throw new EeException(400, NeedSnooze);
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStatus.Snoozed, till, null, uid, ct);
    }

    public async Task DuplicateAsync(string slug, Guid projectId, Guid itemId, Guid uid, Guid dup, CancellationToken ct)
    {
        if (dup == Guid.Empty) throw new EeException(400, NeedDup);
        if (!await store.IssueInProjectAsync(dup, projectId, ct)) throw new EeException(400, BadDuplicate);
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStatus.Duplicate, null, dup, uid, ct);
    }
}
