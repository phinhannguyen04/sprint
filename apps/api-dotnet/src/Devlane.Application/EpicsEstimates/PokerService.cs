using System.Globalization;
using Devlane.Application.Projects;
using Devlane.Domain.EpicsEstimates;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.EpicsEstimates;

public sealed class PokerService(ProjectService projects, IEpicStore issues, IEstimateStore estimates, IPokerStore store, IProjectStore projectStore, IssueSideEffects effects)
{
    private const string Unsure = "?", Break = "☕";
    private static readonly string[] DefaultDeck = ["0", "1", "2", "3", "5", "8", "13", "21"];
    private static EeException NotFound => new(404, "Not found");
    private static EeException BadCard => new(400, "invalid card");
    private static EeException NoRound => new(400, "no active planning poker round");
    private static EeException BadState => new(409, "action not allowed in the current round state");
    private static EeException Forbidden => new(403, "only the round starter or a workspace admin can do this");

    private sealed record Card(string Value, Guid? EstimatePointId, bool Special);

    /// <summary>Kiểm tra quyền và nạp issue thuộc project.</summary>
    private async Task<(ProjectAccess A, EpicIssue Issue)> LoadAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, uid, ct);
        var i = await issues.GetAsync(issueId, ct);
        if (i is null || i.ProjectId != projectId)
        {
            throw NotFound;
        }
        return (a, i);
    }

    /// <summary>Lấy bộ thẻ bài poker từ bộ ước lượng đang dùng, hoặc bộ mặc định.</summary>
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
                if (v == "" || !seen.Add(v))
                {
                    continue;
                }
                outp.Add(new Card(v, p.Id, false));
            }
        }
        if (outp.Count == 0)
        {
            outp.AddRange(DefaultDeck.Select(v => new Card(v, null, false)));
        }
        outp.Add(new Card(Unsure, null, true));
        outp.Add(new Card(Break, null, true));
        return outp;
    }

    /// <summary>Lấy danh sách id thành viên project để gửi sự kiện.</summary>
    private async Task<List<Guid>> AudienceAsync(Guid projectId, CancellationToken ct)
    {
        var seen = new HashSet<Guid>();
        var outp = new List<Guid>();
        foreach (var m in await projectStore.ListMembersAsync(projectId, ct))
        {
            if (m.MemberId is { } id && id != Guid.Empty && seen.Add(id))
            {
                outp.Add(id);
            }
        }
        return outp;
    }

    /// <summary>Kiểm tra người dùng có được điều khiển vòng poker hay không (người bắt đầu hoặc quản trị).</summary>
    private static bool CanManage(ProjectAccess a, PokerRound? r, Guid uid) => (r is not null && r.StartedById == uid) || a.WorkspaceRole >= Roles.Admin;

    /// <summary>Tính thống kê các phiếu bầu: số lượng theo giá trị và các số liệu trên phiếu dạng số.</summary>
    private static Dictionary<string, object?> Stats(List<PokerVote> votes)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var nums = new List<double>();
        foreach (var v in votes)
        {
            counts[v.VoteValue] = counts.GetValueOrDefault(v.VoteValue) + 1;
            if (double.TryParse(v.VoteValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
            {
                nums.Add(f);
            }
        }
        var d = new Dictionary<string, object?>();
        if (nums.Count > 0)
        {
            nums.Sort();
            d["average"] = nums.Sum() / nums.Count;
            d["min"] = nums[0];
            d["max"] = nums[^1];
        }
        string best = "";
        int bestN = 0;
        double bestF = -1;
        foreach (var (v, n) in counts)
        {
            if (v == Unsure || v == Break)
            {
                continue;
            }
            var f = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : 0;
            if (n > bestN || (n == bestN && f > bestF))
            {
                best = v;
                bestN = n;
                bestF = f;
            }
        }
        d["consensus"] = counts.Count == 1 && votes.Count > 1;
        d["numeric_votes"] = nums.Count;
        if (best != "")
        {
            d["suggested"] = best;
        }
        return d;
    }

    /// <summary>Dựng trạng thái poker trả cho client, ẩn giá trị phiếu khi chưa lật bài.</summary>
    private async Task<Dictionary<string, object?>> BuildAsync(ProjectAccess a, EpicIssue issue, Guid uid, CancellationToken ct)
    {
        var round = await store.CurrentAsync(issue.Id, ct);
        var cards = await CardsAsync(issue.ProjectId, ct);
        var st = new Dictionary<string, object?>
        {
            ["round"] = round?.ToResponse(),
            ["cards"] = cards.Select(c =>
            {
                var d = new Dictionary<string, object?> { ["value"] = c.Value };
                if (c.EstimatePointId is { } id)
                {
                    d["estimate_point_id"] = id;
                }
                if (c.Special)
                {
                    d["special"] = true;
                }
                return d;
            }).ToList(),
        };
        var participants = new List<Dictionary<string, object?>>();
        st["participants"] = participants;
        st["history"] = (await store.HistoryAsync(issue.Id, 10, ct)).Select(r => r.ToResponse()).ToList();
        st["can_manage"] = CanManage(a, round, uid);
        if (round is null)
        {
            return Reorder(st);
        }
        var votes = await store.VotesAsync(round.Id, ct);
        var byUser = votes.ToDictionary(v => v.UserId, v => v.VoteValue);
        if (byUser.TryGetValue(uid, out var mine))
        {
            st["my_vote"] = mine;
        }
        var revealed = round.Status != "voting";
        var ids = await AudienceAsync(issue.ProjectId, ct);
        foreach (var id in byUser.Keys)
        {
            if (!ids.Contains(id))
            {
                ids.Add(id);
            }
        }
        foreach (var id in ids)
        {
            var voted = byUser.TryGetValue(id, out var v);
            var p = new Dictionary<string, object?> { ["user_id"] = id, ["voted"] = voted };
            if (voted && revealed)
            {
                p["value"] = v;
            }
            participants.Add(p);
        }
        if (revealed)
        {
            st["stats"] = Stats(votes);
        }
        return Reorder(st);
    }

    /// <summary>Trả về nguyên đối tượng trạng thái.</summary>
    private static Dictionary<string, object?> Reorder(Dictionary<string, object?> st) => st;

    /// <summary>Lấy trạng thái planning poker của issue.</summary>
    public async Task<Dictionary<string, object?>> StateAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    /// <summary>Bắt đầu một vòng poker mới nếu chưa có vòng đang mở.</summary>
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

    /// <summary>Bỏ phiếu trong vòng đang bầu với một thẻ hợp lệ.</summary>
    public async Task<Dictionary<string, object?>> VoteAsync(string slug, Guid projectId, Guid issueId, Guid uid, string value, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        var round = await store.CurrentAsync(i.Id, ct) ?? throw NoRound;
        if (round.Status != "voting")
        {
            throw BadState;
        }
        if (!(await CardsAsync(projectId, ct)).Any(c => c.Value == value))
        {
            throw BadCard;
        }
        await store.UpsertVoteAsync(round.Id, uid, value, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    /// <summary>Rút lại phiếu của người dùng khi vòng còn đang bầu.</summary>
    public async Task<Dictionary<string, object?>> RetractAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        var round = await store.CurrentAsync(i.Id, ct);
        if (round is null || round.Status != "voting")
        {
            throw BadState;
        }
        await store.DeleteVoteAsync(round.Id, uid, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    /// <summary>Nạp vòng hiện tại và bảo đảm người dùng có quyền điều khiển.</summary>
    private async Task<(ProjectAccess A, EpicIssue I, PokerRound R)> ManagedAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i) = await LoadAsync(slug, projectId, issueId, uid, ct);
        var r = await store.CurrentAsync(i.Id, ct) ?? throw NoRound;
        if (!CanManage(a, r, uid))
        {
            throw Forbidden;
        }
        return (a, i, r);
    }

    /// <summary>Lật bài để công bố các phiếu.</summary>
    public async Task<Dictionary<string, object?>> RevealAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i, r) = await ManagedAsync(slug, projectId, issueId, uid, ct);
        if (r.Status != "voting")
        {
            throw BadState;
        }
        r.Status = "revealed";
        r.RevealedAt = DateTime.UtcNow;
        await store.SaveRoundAsync(r, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    /// <summary>Huỷ vòng hiện tại và bắt đầu vòng mới.</summary>
    public async Task<Dictionary<string, object?>> RestartAsync(string slug, Guid projectId, Guid issueId, Guid uid, CancellationToken ct)
    {
        var (a, i, r) = await ManagedAsync(slug, projectId, issueId, uid, ct);
        if (r.Status == "finalized")
        {
            throw BadState;
        }
        r.Status = "discarded";
        await store.SaveRoundAsync(r, ct);
        await store.CreateRoundAsync(new PokerRound { Id = Guid.NewGuid(), WorkspaceId = i.WorkspaceId, ProjectId = i.ProjectId, IssueId = i.Id, Status = "voting", StartedById = uid }, ct);
        return await BuildAsync(a, i, uid, ct);
    }

    /// <summary>Chốt giá trị ước lượng cho issue sau khi đã lật bài.</summary>
    public async Task<Dictionary<string, object?>> FinalizeAsync(string slug, Guid projectId, Guid issueId, Guid uid, string value, CancellationToken ct)
    {
        var (a, i, r) = await ManagedAsync(slug, projectId, issueId, uid, ct);
        if (r.Status != "revealed")
        {
            throw BadState;
        }
        var card = (await CardsAsync(projectId, ct)).FirstOrDefault(c => c.Value == value);
        if (card is null || card.Special)
        {
            throw BadCard;
        }
        if (card.EstimatePointId is { } pid)
        {
            await issues.SetEstimatePointAsync(i.Id, pid, uid, ct);
            r.FinalEstimatePointId = pid;
        }
        r.Status = "finalized";
        r.FinalValue = value;
        r.FinalizedAt = DateTime.UtcNow;
        await store.SaveRoundAsync(r, ct);
        await effects.PokerFinalizedAsync(i.Id, uid, value, ct);
        return await BuildAsync(a, i, uid, ct);
    }
}
