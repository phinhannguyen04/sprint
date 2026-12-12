using Dapper;
using Devlane.Application.Issues;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Issues;

/// <summary>Port of store.IssueSubscriberStore.</summary>
public sealed class IssueSubscriberStore(IDbConnectionFactory db) : IIssueSubscriberStore
{
    /// <summary>Idempotent: re-subscribing is a no-op.</summary>
    public async Task SubscribeAsync(Guid issueId, Guid subscriberId, Guid projectId, Guid workspaceId, CancellationToken ct = default)
    {
        if (issueId == Guid.Empty || subscriberId == Guid.Empty)
        {
            throw new ArgumentException("subscribe: missing issue or subscriber");
        }
        using var c = await db.OpenAsync(ct);
        try
        {
            await c.ExecuteAsync(
                @"INSERT INTO issue_subscribers (id, issue_id, subscriber_id, project_id, workspace_id, created_at, updated_at)
                  VALUES (:id, :iid, :sid, :pid, :ws, :now, :now)",
                new { id = Guid.NewGuid().ToString(), iid = issueId.ToString(), sid = subscriberId.ToString(), pid = projectId.ToString(), ws = workspaceId.ToString(), now = DateTime.UtcNow });
        }
        catch (OracleException e) when (e.Number == 1) { }
    }

    /// <inheritdoc />
    public async Task UnsubscribeAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM issue_subscribers WHERE issue_id = :iid AND subscriber_id = :sid", new { iid = issueId.ToString(), sid = subscriberId.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<Guid>> ListByIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>("SELECT subscriber_id FROM issue_subscribers WHERE issue_id = :iid", new { iid = issueId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<bool> IsSubscribedAsync(Guid issueId, Guid subscriberId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM issue_subscribers WHERE issue_id = :iid AND subscriber_id = :sid",
            new { iid = issueId.ToString(), sid = subscriberId.ToString() }) > 0;
    }
}
