using Dapper;
using Devlane.Application.EpicsEstimates;
using Devlane.Domain.EpicsEstimates;
using Devlane.Infrastructure.Persistence;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.EpicsEstimates;

public sealed class PokerStore(IDbConnectionFactory db) : IPokerStore
{
    private const string Cols = @"id, workspace_id, project_id, issue_id, status, started_by_id, final_value, final_estimate_point_id, revealed_at, finalized_at, created_at, updated_at";

    /// <inheritdoc />
    public async Task<PokerRound?> CurrentAsync(Guid issueId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<PokerRound>(
            $"SELECT {Cols} FROM poker_rounds WHERE issue_id = :id AND status <> 'discarded' ORDER BY created_at DESC FETCH FIRST 1 ROWS ONLY", new { id = issueId.ToString() });
    }

    /// <inheritdoc />
    public async Task CreateRoundAsync(PokerRound r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        r.CreatedAt = r.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"INSERT INTO poker_rounds (id, workspace_id, project_id, issue_id, status, started_by_id, created_at, updated_at)
            VALUES (:id, :ws, :pid, :iid, :st, :sb, :now, :now)",
            new { id = r.Id.ToString(), ws = r.WorkspaceId.ToString(), pid = r.ProjectId.ToString(), iid = r.IssueId.ToString(), st = r.Status, sb = r.StartedById.ToString(), now = r.CreatedAt });
    }

    /// <inheritdoc />
    public async Task SaveRoundAsync(PokerRound r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        r.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(@"UPDATE poker_rounds SET status = :st, final_value = :fv, final_estimate_point_id = :fp, revealed_at = :ra, finalized_at = :fa, updated_at = :now WHERE id = :id",
            new { st = r.Status, fv = r.FinalValue, fp = DbId.Of(r.FinalEstimatePointId), ra = r.RevealedAt, fa = r.FinalizedAt, now = r.UpdatedAt, id = r.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<PokerRound>> HistoryAsync(Guid issueId, int limit, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<PokerRound>(
            $"SELECT {Cols} FROM poker_rounds WHERE issue_id = :id AND status = 'finalized' ORDER BY finalized_at DESC FETCH FIRST {limit} ROWS ONLY", new { id = issueId.ToString() })).ToList();
    }

    /// <inheritdoc />
    public async Task UpsertVoteAsync(Guid roundId, Guid userId, string value, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var p = new { rid = roundId.ToString(), usr = userId.ToString(), v = value, now = DateTime.UtcNow };
        const string upd = "UPDATE poker_votes SET vote_value = :v, updated_at = :now WHERE round_id = :rid AND user_id = :usr";
        if (await c.ExecuteAsync(upd, p) > 0)
        {
            return;
        }
        try
        {
            await c.ExecuteAsync("INSERT INTO poker_votes (id, round_id, user_id, vote_value, created_at, updated_at) VALUES (:id, :rid, :usr, :v, :now, :now)",
                new { id = Guid.NewGuid().ToString(), p.rid, p.usr, p.v, p.now });
        }
        catch (OracleException e) when (e.Number == 1)
        {
            await c.ExecuteAsync(upd, p);
        }
    }

    /// <inheritdoc />
    public async Task DeleteVoteAsync(Guid roundId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM poker_votes WHERE round_id = :rid AND user_id = :usr", new { rid = roundId.ToString(), usr = userId.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<PokerVote>> VotesAsync(Guid roundId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<PokerVote>("SELECT user_id, vote_value FROM poker_votes WHERE round_id = :rid ORDER BY created_at", new { rid = roundId.ToString() })).ToList();
    }
}
