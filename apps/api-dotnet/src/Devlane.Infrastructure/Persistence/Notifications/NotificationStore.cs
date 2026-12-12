using Dapper;
using Devlane.Application.Notifications;
using Devlane.Domain.Notifications;

namespace Devlane.Infrastructure.Persistence.Notifications;

public sealed class NotificationStore(IDbConnectionFactory db) : INotificationStore
{
    private const string Cols = @"id, title, message, sender, receiver_id, workspace_id, project_id, triggered_by_id, entity_identifier,
        entity_name, read_at, snoozed_till, archived_at, created_at, updated_at";

    /// <inheritdoc />
    public async Task CreateManyAsync(IEnumerable<Notification> list, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        foreach (var n in list)
        {
            if (n.Id == Guid.Empty)
            {
                n.Id = Guid.NewGuid();
            }
            await c.ExecuteAsync(
                @"INSERT INTO notifications (id, title, message, sender, triggered_by_id, receiver_id, workspace_id, project_id,
                                             entity_identifier, entity_name)
                  VALUES (:id, :title, :msg, :sender, :trig, :recv, :ws, :proj, :eid, :ename)",
                new
                {
                    id = n.Id.ToString(),
                    title = n.Title,
                    msg = new ClobParam(n.Message),
                    sender = n.Sender ?? "system",
                    trig = n.TriggeredById?.ToString(),
                    recv = n.ReceiverId.ToString(),
                    ws = n.WorkspaceId.ToString(),
                    proj = n.ProjectId?.ToString(),
                    eid = n.EntityIdentifier?.ToString(),
                    ename = n.EntityName,
                });
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Notification>> ListByReceiverAsync(Guid receiverId, Guid? workspaceId, NotifListOpts o, CancellationToken ct)
    {
        var sql = $"SELECT {Cols} FROM notifications WHERE receiver_id = :recv";
        if (workspaceId is not null)
        {
            sql += " AND workspace_id = :ws";
        }
        if (o.UnreadOnly)
        {
            sql += " AND read_at IS NULL";
        }
        if (o.MentionsOnly)
        {
            sql += " AND sender = :mention";
        }
        if (!o.IncludeArchived)
        {
            sql += o.Archived == true ? " AND archived_at IS NOT NULL" : " AND archived_at IS NULL";
        }
        if (!o.IncludeSnoozed)
        {
            sql += " AND (snoozed_till IS NULL OR snoozed_till <= :now)";
        }
        sql += " ORDER BY created_at DESC FETCH FIRST 100 ROWS ONLY";
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        p.Add("recv", receiverId.ToString());
        if (workspaceId is not null)
        {
            p.Add("ws", workspaceId.Value.ToString());
        }
        if (o.MentionsOnly)
        {
            p.Add("mention", NotifSender.Mentioned);
        }
        if (!o.IncludeSnoozed)
        {
            p.Add("now", DateTime.UtcNow);
        }
        return (await c.QueryAsync<Notification>(sql, p)).AsList();
    }

    /// <inheritdoc />
    public async Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Notification>($"SELECT {Cols} FROM notifications WHERE id = :id", new { id = id.ToString() });
    }

    /// <summary>Cập nhật một cột của thông báo thuộc người nhận.</summary>
    private async Task SetAsync(Guid id, Guid receiverId, string col, DateTime? value, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync($"UPDATE notifications SET {col} = :v, updated_at = :now WHERE id = :id AND receiver_id = :recv",
            new { v = value, now = DateTime.UtcNow, id = id.ToString(), recv = receiverId.ToString() });
    }

    /// <inheritdoc />
    public Task MarkReadAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "read_at", DateTime.UtcNow, ct);
    /// <inheritdoc />
    public Task MarkUnreadAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "read_at", null, ct);
    /// <inheritdoc />
    public Task SnoozeAsync(Guid id, Guid recv, DateTime until, CancellationToken ct) => SetAsync(id, recv, "snoozed_till", until, ct);
    /// <inheritdoc />
    public Task UnsnoozeAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "snoozed_till", null, ct);
    /// <inheritdoc />
    public Task ArchiveAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "archived_at", DateTime.UtcNow, ct);
    /// <inheritdoc />
    public Task UnarchiveAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "archived_at", null, ct);

    /// <inheritdoc />
    public async Task MarkAllReadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sql = @"UPDATE notifications SET read_at = :now, updated_at = :now
                    WHERE receiver_id = :recv AND read_at IS NULL AND archived_at IS NULL AND (snoozed_till IS NULL OR snoozed_till <= :now)";
        if (workspaceId is not null)
        {
            sql += " AND workspace_id = :ws";
        }
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(sql, new { now, recv = receiverId.ToString(), ws = workspaceId?.ToString() });
    }

    /// <inheritdoc />
    public async Task<(long Total, long Mentions)> CountUnreadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct)
    {
        var sql = @"SELECT COUNT(*) AS total, NVL(SUM(CASE WHEN sender = :mention THEN 1 ELSE 0 END), 0) AS mentions
                    FROM notifications WHERE receiver_id = :recv AND read_at IS NULL AND archived_at IS NULL
                      AND (snoozed_till IS NULL OR snoozed_till <= :now)";
        if (workspaceId is not null)
        {
            sql += " AND workspace_id = :ws";
        }
        using var c = await db.OpenAsync(ct);
        var r = await c.QuerySingleAsync<CountRow>(sql,
            new { mention = NotifSender.Mentioned, recv = receiverId.ToString(), now = DateTime.UtcNow, ws = workspaceId?.ToString() });
        return (r.Total, r.Mentions);
    }

    /// <inheritdoc />
    public async Task DeleteByEntityAsync(Guid entityId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM notifications WHERE entity_identifier = :e", new { e = entityId.ToString() });
    }
}
