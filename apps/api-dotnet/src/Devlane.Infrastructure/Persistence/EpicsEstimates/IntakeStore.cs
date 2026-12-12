using Dapper;
using Devlane.Application.EpicsEstimates;
using Devlane.Domain.EpicsEstimates;
using Devlane.Infrastructure.Persistence;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.EpicsEstimates;

public sealed class IntakeStore(IDbConnectionFactory db) : IIntakeStore
{
    private const string Cols = @"id, intake_id, issue_id, status, snoozed_till, duplicate_to_id, source, source_email, external_source, external_id, extra,
        project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task<Guid> GetOrCreateDefaultAsync(Guid projectId, Guid workspaceId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        const string sel = "SELECT id FROM intakes WHERE project_id = :pid AND is_default = 1 AND deleted_at IS NULL FETCH FIRST 1 ROWS ONLY";
        var existing = await c.QueryFirstOrDefaultAsync<string>(sel, new { pid = projectId.ToString() });
        if (existing is not null)
        {
            return Guid.Parse(existing);
        }
        var id = Guid.NewGuid();
        try
        {
            var now = DateTime.UtcNow;
            await c.ExecuteAsync(@"INSERT INTO intakes (id, name, is_default, project_id, workspace_id, created_at, updated_at, created_by_id, updated_by_id)
                VALUES (:id, 'Intake', 1, :pid, :ws, :now, :now, :u, :u)",
                new { id = id.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now, u = userId.ToString() });
            return id;
        }
        catch (OracleException e) when (e.Number == 1)
        {
            // Lost the race on the unique default-intake index: re-read the winner's row.
            var again = await c.QueryFirstAsync<string>(sel, new { pid = projectId.ToString() });
            return Guid.Parse(again);
        }
    }

    /// <inheritdoc />
    public async Task BackfillDraftIssuesAsync(Guid intakeId, Guid projectId, Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var drafts = (await c.QueryAsync<Guid>(@"SELECT id FROM issues WHERE project_id = :pid AND is_draft = 1 AND deleted_at IS NULL
            AND id NOT IN (SELECT issue_id FROM intake_issues WHERE project_id = :pid AND deleted_at IS NULL)", new { pid = projectId.ToString() })).ToList();
        var now = DateTime.UtcNow;
        foreach (var d in drafts)
        {
            await c.ExecuteAsync(@"INSERT INTO intake_issues (id, intake_id, issue_id, status, source, project_id, workspace_id, created_at, updated_at)
                VALUES (:id, :iid, :isid, -2, 'IN_APP', :pid, :ws, :now, :now)",
                new { id = Guid.NewGuid().ToString(), iid = intakeId.ToString(), isid = d.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now });
        }
    }

    /// <inheritdoc />
    public async Task WakeSnoozedAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(@"UPDATE intake_issues SET status = -2, snoozed_till = NULL, updated_at = :now
            WHERE project_id = :pid AND deleted_at IS NULL AND status = 0 AND snoozed_till IS NOT NULL AND snoozed_till <= :now",
            new { now = DateTime.UtcNow, pid = projectId.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<IntakeRow>> ListAsync(Guid projectId, int[]? statuses, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var filter = statuses is { Length: > 0 } ? $" AND status IN ({string.Join(",", statuses)})" : "";
        return (await c.QueryAsync<IntakeRow>($"SELECT {Cols} FROM intake_issues WHERE project_id = :pid AND deleted_at IS NULL{filter} ORDER BY created_at DESC",
            new { pid = projectId.ToString() })).ToList();
    }

    /// <inheritdoc />
    public async Task<IntakeRow?> GetAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IntakeRow>($"SELECT {Cols} FROM intake_issues WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<long> CountPendingAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<long>(@"SELECT COUNT(*) FROM intake_issues WHERE project_id = :pid AND deleted_at IS NULL
            AND (status = -2 OR (status = 0 AND snoozed_till IS NOT NULL AND snoozed_till <= :now))", new { pid = projectId.ToString(), now = DateTime.UtcNow });
    }

    /// <summary>Atomically clears the work item's draft flag and marks the intake item accepted. Returns false if either row vanished.</summary>
    public async Task<bool> AcceptAsync(Guid itemId, Guid issueId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        var a = await c.ExecuteAsync("UPDATE issues SET is_draft = 0, updated_at = :now WHERE id = :id AND deleted_at IS NULL", new { now, id = issueId.ToString() }, tx);
        if (a == 0)
        {
            tx.Rollback();
            return false;
        }
        var b = await c.ExecuteAsync("UPDATE intake_issues SET status = 1, snoozed_till = NULL, updated_by_id = :u, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now, u = userId.ToString(), id = itemId.ToString() }, tx);
        if (b == 0)
        {
            tx.Rollback();
            return false;
        }
        tx.Commit();
        return true;
    }

    /// <inheritdoc />
    public async Task SetStatusAsync(Guid id, int status, DateTime? snoozedTill, Guid? duplicateTo, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var dup = duplicateTo is null ? "" : ", duplicate_to_id = :dup";
        await c.ExecuteAsync($"UPDATE intake_issues SET status = :st, snoozed_till = :till{dup}, updated_by_id = :u, updated_at = :now WHERE id = :id",
            new { st = status, till = snoozedTill, dup = DbId.Of(duplicateTo), u = userId.ToString(), now = DateTime.UtcNow, id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, IntakeIssueSummary>> IssueSummariesAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var res = new Dictionary<Guid, IntakeIssueSummary>();
        foreach (var id in ids.Distinct())
        {
            var r = await c.QueryFirstOrDefaultAsync<IntakeIssueSummary>(
                "SELECT id, name, sequence_id, priority, created_at FROM issues WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
            if (r is not null)
            {
                res[id] = r;
            }
        }
        return res;
    }

    /// <inheritdoc />
    public async Task<bool> IssueInProjectAsync(Guid issueId, Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM issues WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
            new { id = issueId.ToString(), pid = projectId.ToString() }) > 0;
    }
}
