using System.Globalization;
using Devlane.Api.Features.Projects;
using Devlane.Api.Models;

namespace Devlane.Api.Features.EpicsEstimates;

/// <summary>Carries the HTTP status + message the Go handler would have answered with.</summary>
public sealed class EeException(int status, string msg) : Exception(msg) { public int Status { get; } = status; }

public sealed class EpicService(ProjectService projects, EpicStore store, IssueSideEffects effects)
{
    private static EeException NotFound => new(404, "Not found");
    private static EeException Failed(string what) => new(500, what);

    public async Task<IReadOnlyList<EpicIssue>> ListAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        return await store.ListEpicsAsync(projectId, ct);
    }

    public async Task<Dictionary<Guid, Dictionary<string, int>>> ProgressAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var dist = await store.ProgressAsync(projectId, ct);
        foreach (var m in dist.Values) m["total"] = m.Values.Sum();
        return dist;
    }

    private async Task ValidateAsync(ProjectAccess a, Guid? stateId, IEnumerable<Guid>? labels, IEnumerable<Guid>? assignees, string fail, CancellationToken ct)
    {
        if (stateId is not null && !await store.StateInProjectAsync(stateId.Value, a.Project.Id, ct)) throw Failed(fail);
        foreach (var l in labels ?? []) if (!await store.LabelInProjectAsync(l, a.Project.Id, ct)) throw Failed(fail);
        foreach (var u in assignees ?? []) if (!await store.IsWorkspaceMemberAsync(a.Workspace.Id, u, ct)) throw Failed(fail);
    }

    public async Task<EpicIssue> CreateAsync(string slug, Guid projectId, Guid uid, string name, string description, string priority, Guid? stateId,
        List<Guid> assignees, List<Guid> labels, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        await ValidateAsync(a, stateId, labels, assignees, "Failed to create epic", ct);
        var e = new EpicIssue
        {
            Id = Guid.NewGuid(), Name = name, ProjectId = projectId, WorkspaceId = a.Workspace.Id, CreatedById = uid,
            DescriptionHtml = description, Priority = priority, StateId = stateId ?? await store.DefaultStateAsync(projectId, ct),
            AssigneeIds = assignees, LabelIds = labels,
        };
        var created = await store.CreateAsync(e, ct);
        await effects.CreatedAsync(created.Id, uid, assignees, ct);
        return created;
    }

    public async Task<EpicIssue> GetAsync(string slug, Guid projectId, Guid epicId, Guid uid, CancellationToken ct)
    {
        await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var e = await store.GetAsync(epicId, ct);
        if (e is null || e.ProjectId != projectId || !e.IsEpic) throw NotFound;
        return e;
    }

    public async Task<EpicIssue> UpdateAsync(string slug, Guid projectId, Guid epicId, Guid uid, string? name, string? priority, string? description,
        Guid? stateId, List<Guid>? assignees, List<Guid>? labels, CancellationToken ct)
    {
        var e = await GetAsync(slug, projectId, epicId, uid, ct);
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        await ValidateAsync(a, stateId, labels, assignees, "Failed to update epic", ct);
        var before = await effects.SnapshotAsync(epicId, ct);
        var oldAssignees = before is null ? [] : (await effects.SnapshotAssigneesAsync(epicId, ct));
        await store.UpdateAsync(e, uid, name, priority, description, description is not null, stateId, assignees, labels, ct);
        if (before is not null) await effects.UpdatedAsync(before, uid, assignees, oldAssignees, ct);
        return (await store.GetAsync(epicId, ct)) ?? throw NotFound;
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid epicId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        var before = await effects.SnapshotAsync(epicId, ct);
        await store.SoftDeleteAsync(epicId, ct);
        if (before is not null) await effects.DeletedAsync(before, ct);
    }

    public async Task<IReadOnlyList<EpicIssue>> ListChildrenAsync(string slug, Guid projectId, Guid epicId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        return await store.ListChildrenAsync(epicId, ct);
    }

    private async Task<EpicIssue> IssueAsync(Guid projectId, Guid issueId, CancellationToken ct)
    {
        var i = await store.GetAsync(issueId, ct);
        if (i is null || i.ProjectId != projectId) throw NotFound;
        return i;
    }

    public async Task AddIssueAsync(string slug, Guid projectId, Guid epicId, Guid issueId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        await IssueAsync(projectId, issueId, ct);
        await store.SetParentAsync(issueId, epicId, uid, ct);
    }

    public async Task RemoveIssueAsync(string slug, Guid projectId, Guid epicId, Guid issueId, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, epicId, uid, ct);
        var i = await IssueAsync(projectId, issueId, ct);
        if (i.ParentId != epicId) throw NotFound;
        await store.SetParentAsync(issueId, null, uid, ct);
    }
}

public sealed class EstimateService(ProjectService projects, EstimateStore store)
{
    private static EeException NotFound => new(404, "Not found");

    private async Task<ProjectAccess> AccessAsync(string slug, Guid projectId, Guid uid, CancellationToken ct) => await projects.GetWithRoleAsync(slug, projectId, uid, ct);

    private async Task<Estimate> LoadAsync(Estimate e, CancellationToken ct) { e.Points = await store.ListPointsAsync(e.Id, ct); return e; }

    public async Task<List<Estimate>> ListAsync(string slug, Guid projectId, Guid uid, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, uid, ct);
        var list = await store.ListByProjectAsync(projectId, ct);
        foreach (var e in list) await LoadAsync(e, ct);
        return list;
    }

    public async Task<Estimate> GetAsync(string slug, Guid projectId, Guid id, Guid uid, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, uid, ct);
        var e = await store.GetAsync(id, ct);
        if (e is null || e.ProjectId != projectId) throw NotFound;
        return await LoadAsync(e, ct);
    }

    public async Task<Estimate> CreateAsync(string slug, Guid projectId, Guid uid, string name, string description, string type, bool lastUsed,
        List<EstimatePointInput> points, CancellationToken ct)
    {
        var a = await AccessAsync(slug, projectId, uid, ct);
        var e = new Estimate
        {
            Id = Guid.NewGuid(), Name = name, Description = description, Type = type == "" ? "categories" : type, LastUsed = lastUsed,
            ProjectId = projectId, WorkspaceId = a.Workspace.Id, CreatedById = uid, UpdatedById = uid,
        };
        await store.CreateAsync(e, ct);
        await store.ReplacePointsAsync(e, points, uid, ct);
        if (lastUsed) await store.ClearLastUsedExceptAsync(projectId, e.Id, ct);
        return await LoadAsync(e, ct);
    }

    public async Task<Estimate> UpdateAsync(string slug, Guid projectId, Guid id, Guid uid, string? name, string? description, string? type, bool? lastUsed,
        List<EstimatePointInput>? points, CancellationToken ct)
    {
        var e = await GetAsync(slug, projectId, id, uid, ct);
        if (name is not null) e.Name = name;
        if (description is not null) e.Description = description;
        if (!string.IsNullOrEmpty(type)) e.Type = type;
        if (lastUsed is not null) e.LastUsed = lastUsed.Value;
        e.UpdatedById = uid;
        await store.UpdateAsync(e, ct);
        if (points is not null) await store.ReplacePointsAsync(e, points, uid, ct);
        if (lastUsed == true) await store.ClearLastUsedExceptAsync(projectId, e.Id, ct);
        return await LoadAsync(e, ct);
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid id, Guid uid, CancellationToken ct)
    {
        await GetAsync(slug, projectId, id, uid, ct);
        await store.DeleteAsync(id, ct);
    }
}

public sealed class IntakeService(ProjectService projects, IntakeStore store)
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
                ["id"] = s.Id, ["name"] = s.Name, ["sequence_id"] = s.SequenceId, ["priority"] = s.Priority ?? "", ["created_at"] = Jx.U(s.CreatedAt),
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
        await store.SetStatusAsync(it.Id, IntakeStore.Declined, null, null, uid, ct);
    }

    public async Task SnoozeAsync(string slug, Guid projectId, Guid itemId, Guid uid, DateTime till, CancellationToken ct)
    {
        if (till <= DateTime.UtcNow) throw new EeException(400, NeedSnooze);
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStore.Snoozed, till, null, uid, ct);
    }

    public async Task DuplicateAsync(string slug, Guid projectId, Guid itemId, Guid uid, Guid dup, CancellationToken ct)
    {
        if (dup == Guid.Empty) throw new EeException(400, NeedDup);
        if (!await store.IssueInProjectAsync(dup, projectId, ct)) throw new EeException(400, BadDuplicate);
        var it = await ItemAsync(slug, projectId, itemId, uid, ct);
        await store.SetStatusAsync(it.Id, IntakeStore.Duplicate, null, dup, uid, ct);
    }
}

public sealed class PokerService(ProjectService projects, EpicStore issues, EstimateStore estimates, PokerStore store, ProjectStore projectStore, IssueSideEffects effects)
{
    private const string Unsure = "?", Break = "☕";
    private static readonly string[] DefaultDeck = ["0", "1", "2", "3", "5", "8", "13", "21"];
    private static EeException NotFound => new(404, "Not found");
    private static EeException BadCard => new(400, "invalid card");
    private static EeException NoRound => new(400, "no active planning poker round");
    private static EeException BadState => new(409, "action not allowed in the current round state");
    private static EeException Forbidden => new(403, "only the round starter or a workspace admin can do this");

    private sealed record Card(string Value, Guid? EstimatePointId, bool Special);

    private async Task<(ProjectAccess A, EpicIssue Issue)> LoadAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var i = await issues.GetAsync(issueId, ct);
        if (i is null || i.ProjectId != projectId) throw NotFound;
        return (a, i);
    }

    private async Task<List<Card>> CardsAsync(Guid projectId, CancellationToken ct)
    {
        var outp = new List<Card>();
        var list = await estimates.ListByProjectAsync(projectId, ct);
        if (list.Count > 0)
        {
            var active = list.FirstOrDefault(e => e.LastUsed) ?? list[0];
            var seen = new HashSet<string>();
            foreach (var p in await estimates.ListPointsAsync(active.Id, ct))
            {
                var v = p.PointValue.Trim();
                if (v == "" || !seen.Add(v)) continue;
                outp.Add(new Card(v, p.Id, false));
            }
        }
        if (outp.Count == 0) outp.AddRange(DefaultDeck.Select(v => new Card(v, null, false)));
        outp.Add(new Card(Unsure, null, true));
        outp.Add(new Card(Break, null, true));
        return outp;
    }

    private async Task<List<Guid>> AudienceAsync(Guid projectId, CancellationToken ct)
    {
        var seen = new HashSet<Guid>(); var outp = new List<Guid>();
        foreach (var m in await projectStore.ListMembersAsync(projectId, ct))
            if (m.MemberId is { } id && id != Guid.Empty && seen.Add(id)) outp.Add(id);
        return outp;
    }

    private static bool CanManage(ProjectAccess a, PokerRound? r, Guid uid) => (r is not null && r.StartedById == uid) || a.WorkspaceRole >= Roles.Admin;

    private static Dictionary<string, object?> Stats(List<PokerVote> votes)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var nums = new List<double>();
        foreach (var v in votes)
        {
            counts[v.VoteValue] = counts.GetValueOrDefault(v.VoteValue) + 1;
            if (double.TryParse(v.VoteValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) nums.Add(f);
        }
        var d = new Dictionary<string, object?>();
        if (nums.Count > 0)
        {
            nums.Sort();
            d["average"] = nums.Sum() / nums.Count; d["min"] = nums[0]; d["max"] = nums[^1];
        }
        string best = ""; int bestN = 0; double bestF = -1;
        foreach (var (v, n) in counts)
        {
            if (v == Unsure || v == Break) continue;
            var f = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : 0;
            if (n > bestN || (n == bestN && f > bestF)) { best = v; bestN = n; bestF = f; }
        }
        d["consensus"] = counts.Count == 1 && votes.Count > 1;
        d["numeric_votes"] = nums.Count;
        if (best != "") d["suggested"] = best;
        return d;
    }

    private async Task<Dictionary<string, object?>> BuildAsync(ProjectAccess a, EpicIssue issue, Guid uid, CancellationToken ct)
    {
        var round = await store.CurrentAsync(issue.Id, ct);
        var cards = await CardsAsync(issue.ProjectId, ct);
        var st = new Dictionary<string, object?>
        {
            ["round"] = round?.ToJson(),
            ["cards"] = cards.Select(c =>
            {
                var d = new Dictionary<string, object?> { ["value"] = c.Value };
                if (c.EstimatePointId is { } id) d["estimate_point_id"] = id;
                if (c.Special) d["special"] = true;
                return d;
            }).ToList(),
        };
        var participants = new List<Dictionary<string, object?>>();
        st["participants"] = participants;
        st["history"] = (await store.HistoryAsync(issue.Id, 10, ct)).Select(r => r.ToJson()).ToList();
        st["can_manage"] = CanManage(a, round, uid);
        if (round is null) return Reorder(st);
        var votes = await store.VotesAsync(round.Id, ct);
        var byUser = votes.ToDictionary(v => v.UserId, v => v.VoteValue);
        if (byUser.TryGetValue(uid, out var mine)) st["my_vote"] = mine;
        var revealed = round.Status != "voting";
        var ids = await AudienceAsync(issue.ProjectId, ct);
        foreach (var id in byUser.Keys) if (!ids.Contains(id)) ids.Add(id);
        foreach (var id in ids)
        {
            var voted = byUser.TryGetValue(id, out var v);
            var p = new Dictionary<string, object?> { ["user_id"] = id, ["voted"] = voted };
            if (voted && revealed) p["value"] = v;
            participants.Add(p);
        }
        if (revealed) st["stats"] = Stats(votes);
        return Reorder(st);
    }

    private static Dictionary<string, object?> Reorder(Dictionary<string, object?> st) => st;

    public async Task<Dictionary<string, object?>> StateAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    public async Task<Dictionary<string, object?>> StartAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        var cur = await store.CurrentAsync(i.Id, ct);
        if (cur is null || cur.Status == "finalized")
        {
            await store.CreateRoundAsync(new PokerRound { Id = Guid.NewGuid(), WorkspaceId = i.WorkspaceId, ProjectId = i.ProjectId, IssueId = i.Id, Status = "voting", StartedById = uid }, ct);
            await effects.PokerStartedAsync(i.Id, uid, ct);
        }
        return await BuildAsync(a, i, uid, ct);
    }

    public async Task<Dictionary<string, object?>> VoteAsync(string slug, Guid projectId, Guid issueId, Guid uid, string value, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        var round = await store.CurrentAsync(i.Id, ct) ?? throw NoRound;
        if (round.Status != "voting") throw BadState;
        if (!(await CardsAsync(projectId, ct)).Any(c => c.Value == value)) throw BadCard;
        await store.UpsertVoteAsync(round.Id, uid, value, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    public async Task<Dictionary<string, object?>> RetractAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        var round = await store.CurrentAsync(i.Id, ct);
        if (round is null || round.Status != "voting") throw BadState;
        await store.DeleteVoteAsync(round.Id, uid, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    private async Task<(ProjectAccess A, EpicIssue I, PokerRound R)> ManagedAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        var r = await store.CurrentAsync(i.Id, ct) ?? throw NoRound;
        if (!CanManage(a, r, uid)) throw Forbidden;
        return (a, i, r);
    }

    public async Task<Dictionary<string, object?>> RevealAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i, r) = await ManagedAsync(slug, projectId, issueId, uid, ct);
        if (r.Status != "voting") throw BadState;
        r.Status = "revealed"; r.RevealedAt = DateTime.UtcNow;
        await store.SaveRoundAsync(r, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    public async Task<Dictionary<string, object?>> RestartAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i, r) = await ManagedAsync(slug, projectId, issueId, uid, ct);
        if (r.Status == "finalized") throw BadState;
        r.Status = "discarded";
        await store.SaveRoundAsync(r, ct);
        await store.CreateRoundAsync(new PokerRound { Id = Guid.NewGuid(), WorkspaceId = i.WorkspaceId, ProjectId = i.ProjectId, IssueId = i.Id, Status = "voting", StartedById = uid }, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    public async Task<Dictionary<string, object?>> FinalizeAsync(string slug, Guid projectId, Guid issueId, Guid uid, string value, CancellationToken ct)
    {
        var (a, i, r) = await ManagedAsync(slug, projectId, issueId, uid, ct);
        if (r.Status != "revealed") throw BadState;
        var card = (await CardsAsync(projectId, ct)).FirstOrDefault(c => c.Value == value);
        if (card is null || card.Special) throw BadCard;
        if (card.EstimatePointId is { } pid)
        {
            await issues.SetEstimatePointAsync(i.Id, pid, uid, ct);
            r.FinalEstimatePointId = pid;
        }
        r.Status = "finalized"; r.FinalValue = value; r.FinalizedAt = DateTime.UtcNow;
        await store.SaveRoundAsync(r, ct);
        await effects.PokerFinalizedAsync(i.Id, uid, value, ct);
        return await BuildAsync(a, i, uid, ct);
    }
}
