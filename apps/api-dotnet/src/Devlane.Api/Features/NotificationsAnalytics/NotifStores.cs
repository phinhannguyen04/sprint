using Dapper;
using Devlane.Api.Data;
using Devlane.Api.Features.Projects;

namespace Devlane.Api.Features.NotificationsAnalytics;

/// <summary>Port of store.NotificationStore.</summary>
public sealed class CountRow { public long Total { get; set; } public long Mentions { get; set; } }
public sealed class UnreadRow { public string SenderId { get; set; } = ""; public long N { get; set; } }

public sealed class NotificationStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, title, message, sender, receiver_id, workspace_id, project_id, triggered_by_id, entity_identifier,
        entity_name, read_at, snoozed_till, archived_at, created_at, updated_at";

    public async Task CreateManyAsync(IEnumerable<Notification> list, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        foreach (var n in list)
        {
            if (n.Id == Guid.Empty) n.Id = Guid.NewGuid();
            await c.ExecuteAsync(
                @"INSERT INTO notifications (id, title, message, sender, triggered_by_id, receiver_id, workspace_id, project_id,
                                             entity_identifier, entity_name)
                  VALUES (:id, :title, :msg, :sender, :trig, :recv, :ws, :proj, :eid, :ename)",
                new
                {
                    id = n.Id.ToString(), title = n.Title, msg = new ClobParam(n.Message), sender = n.Sender ?? "system",
                    trig = n.TriggeredById?.ToString(), recv = n.ReceiverId.ToString(), ws = n.WorkspaceId.ToString(),
                    proj = n.ProjectId?.ToString(), eid = n.EntityIdentifier?.ToString(), ename = n.EntityName,
                });
        }
    }

    public async Task<IReadOnlyList<Notification>> ListByReceiverAsync(Guid receiverId, Guid? workspaceId, NotifListOpts o, CancellationToken ct)
    {
        var sql = $"SELECT {Cols} FROM notifications WHERE receiver_id = :recv";
        if (workspaceId is not null) sql += " AND workspace_id = :ws";
        if (o.UnreadOnly) sql += " AND read_at IS NULL";
        if (o.MentionsOnly) sql += " AND sender = :mention";
        if (!o.IncludeArchived) sql += o.Archived == true ? " AND archived_at IS NOT NULL" : " AND archived_at IS NULL";
        if (!o.IncludeSnoozed) sql += " AND (snoozed_till IS NULL OR snoozed_till <= :now)";
        sql += " ORDER BY created_at DESC FETCH FIRST 100 ROWS ONLY";
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        p.Add("recv", receiverId.ToString());
        if (workspaceId is not null) p.Add("ws", workspaceId.Value.ToString());
        if (o.MentionsOnly) p.Add("mention", NotifSender.Mentioned);
        if (!o.IncludeSnoozed) p.Add("now", DateTime.UtcNow);
        return (await c.QueryAsync<Notification>(sql, p)).AsList();
    }

    public async Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Notification>($"SELECT {Cols} FROM notifications WHERE id = :id", new { id = id.ToString() });
    }

    private async Task SetAsync(Guid id, Guid receiverId, string col, DateTime? value, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync($"UPDATE notifications SET {col} = :v, updated_at = :now WHERE id = :id AND receiver_id = :recv",
            new { v = value, now = DateTime.UtcNow, id = id.ToString(), recv = receiverId.ToString() });
    }

    public Task MarkReadAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "read_at", DateTime.UtcNow, ct);
    public Task MarkUnreadAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "read_at", null, ct);
    public Task SnoozeAsync(Guid id, Guid recv, DateTime until, CancellationToken ct) => SetAsync(id, recv, "snoozed_till", until, ct);
    public Task UnsnoozeAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "snoozed_till", null, ct);
    public Task ArchiveAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "archived_at", DateTime.UtcNow, ct);
    public Task UnarchiveAsync(Guid id, Guid recv, CancellationToken ct) => SetAsync(id, recv, "archived_at", null, ct);

    public async Task MarkAllReadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sql = @"UPDATE notifications SET read_at = :now, updated_at = :now
                    WHERE receiver_id = :recv AND read_at IS NULL AND archived_at IS NULL AND (snoozed_till IS NULL OR snoozed_till <= :now)";
        if (workspaceId is not null) sql += " AND workspace_id = :ws";
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(sql, new { now, recv = receiverId.ToString(), ws = workspaceId?.ToString() });
    }

    public async Task<(long Total, long Mentions)> CountUnreadAsync(Guid receiverId, Guid? workspaceId, CancellationToken ct)
    {
        var sql = @"SELECT COUNT(*) AS total, NVL(SUM(CASE WHEN sender = :mention THEN 1 ELSE 0 END), 0) AS mentions
                    FROM notifications WHERE receiver_id = :recv AND read_at IS NULL AND archived_at IS NULL
                      AND (snoozed_till IS NULL OR snoozed_till <= :now)";
        if (workspaceId is not null) sql += " AND workspace_id = :ws";
        using var c = await db.OpenAsync(ct);
        var r = await c.QuerySingleAsync<CountRow>(sql,
            new { mention = NotifSender.Mentioned, recv = receiverId.ToString(), now = DateTime.UtcNow, ws = workspaceId?.ToString() });
        return (r.Total, r.Mentions);
    }

    public async Task DeleteByEntityAsync(Guid entityId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM notifications WHERE entity_identifier = :e", new { e = entityId.ToString() });
    }
}

/// <summary>Port of store.UserNotificationPreferenceStore (scoped rows; the account-level row is also handled by AccountStore).</summary>
public sealed class NotifPrefStore(IDbConnectionFactory db)
{
    private const string Cols = @"property_change, state_change, comment_enabled, mention, issue_completed, email_property_change,
        email_state_change, email_comment, email_mention, email_issue_completed";

    public async Task<NotifPref?> GetScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct)
    {
        var sql = $"SELECT {Cols} FROM user_notification_preferences WHERE user_id = :usr";
        sql += workspaceId is null ? " AND workspace_id IS NULL" : " AND workspace_id = :ws";
        sql += projectId is null ? " AND project_id IS NULL" : " AND project_id = :proj";
        var p = new DynamicParameters();
        p.Add("usr", userId.ToString());
        if (workspaceId is not null) p.Add("ws", workspaceId.Value.ToString());
        if (projectId is not null) p.Add("proj", projectId.Value.ToString());
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<NotifPref>(sql, p);
    }

    /// <summary>Most specific row: project, else workspace, else account. Null when nothing is stored.</summary>
    public async Task<NotifPref?> ResolveAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct)
    {
        if (projectId is not null && await GetScopedAsync(userId, workspaceId, projectId, ct) is { } p) return p;
        if (workspaceId is not null && await GetScopedAsync(userId, workspaceId, null, ct) is { } w) return w;
        return await GetScopedAsync(userId, null, null, ct);
    }

    public async Task UpsertScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, NotifPref p, CancellationToken ct)
    {
        var where = " WHERE user_id = :usr" + (workspaceId is null ? " AND workspace_id IS NULL" : " AND workspace_id = :ws")
                    + (projectId is null ? " AND project_id IS NULL" : " AND project_id = :proj");
        var args = new DynamicParameters();
        args.Add("usr", userId.ToString());
        if (workspaceId is not null) args.Add("ws", workspaceId.Value.ToString());
        if (projectId is not null) args.Add("proj", projectId.Value.ToString());
        args.Add("now", DateTime.UtcNow);
        args.Add("a", p.PropertyChange ? 1 : 0); args.Add("b", p.StateChange ? 1 : 0); args.Add("cm", p.CommentEnabled ? 1 : 0);
        args.Add("d", p.Mention ? 1 : 0); args.Add("e", p.IssueCompleted ? 1 : 0); args.Add("ea", p.EmailPropertyChange ? 1 : 0);
        args.Add("eb", p.EmailStateChange ? 1 : 0); args.Add("ec", p.EmailComment ? 1 : 0); args.Add("ed", p.EmailMention ? 1 : 0);
        args.Add("ee", p.EmailIssueCompleted ? 1 : 0);
        using var c = await db.OpenAsync(ct);
        var n = await c.ExecuteAsync(
            @"UPDATE user_notification_preferences SET property_change = :a, state_change = :b, comment_enabled = :cm, mention = :d,
                issue_completed = :e, email_property_change = :ea, email_state_change = :eb, email_comment = :ec,
                email_mention = :ed, email_issue_completed = :ee, updated_at = :now" + where, args);
        if (n > 0) return;
        args.Add("id", Guid.NewGuid().ToString());
        args.Add("wsv", workspaceId?.ToString());
        args.Add("projv", projectId?.ToString());
        await c.ExecuteAsync(
            @"INSERT INTO user_notification_preferences (id, user_id, workspace_id, project_id, property_change, state_change, comment_enabled,
                mention, issue_completed, email_property_change, email_state_change, email_comment, email_mention, email_issue_completed)
              VALUES (:id, :usr, :wsv, :projv, :a, :b, :cm, :d, :e, :ea, :eb, :ec, :ed, :ee)", args);
    }
}

/// <summary>Port of store.DirectMessageStore.</summary>
public sealed class DirectMessageStore(IDbConnectionFactory db)
{
    private const string Cols = "id, workspace_id, sender_id, receiver_id, body, read_at, created_at, updated_at";

    public async Task CreateAsync(DirectMessage m, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        m.Id = m.Id == Guid.Empty ? Guid.NewGuid() : m.Id;
        await c.ExecuteAsync(
            "INSERT INTO direct_messages (id, workspace_id, sender_id, receiver_id, body) VALUES (:id, :ws, :s, :r, :body)",
            new { id = m.Id.ToString(), ws = m.WorkspaceId.ToString(), s = m.SenderId.ToString(), r = m.ReceiverId.ToString(), body = new ClobParam(m.Body) });
        var fresh = await c.QuerySingleAsync<DirectMessage>($"SELECT {Cols} FROM direct_messages WHERE id = :id", new { id = m.Id.ToString() });
        m.CreatedAt = fresh.CreatedAt; m.UpdatedAt = fresh.UpdatedAt;
    }

    public async Task<List<DirectMessage>> ListBetweenAsync(Guid ws, Guid a, Guid b, DateTime? after, int limit, CancellationToken ct)
    {
        var sql = $@"SELECT {Cols} FROM direct_messages WHERE workspace_id = :ws
                     AND ((sender_id = :a AND receiver_id = :b) OR (sender_id = :b AND receiver_id = :a))";
        if (after is not null) sql += " AND created_at > :after";
        sql += " ORDER BY created_at DESC FETCH FIRST :lim ROWS ONLY";
        var p = new DynamicParameters();
        p.Add("ws", ws.ToString()); p.Add("a", a.ToString()); p.Add("b", b.ToString());
        if (after is not null) p.Add("after", after.Value);
        p.Add("lim", limit);
        using var c = await db.OpenAsync(ct);
        var list = (await c.QueryAsync<DirectMessage>(sql, p)).AsList();
        list.Reverse();
        return list;
    }

    public async Task MarkThreadReadAsync(Guid ws, Guid me, Guid peer, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"UPDATE direct_messages SET read_at = :now, updated_at = :now
              WHERE workspace_id = :ws AND receiver_id = :me AND sender_id = :peer AND read_at IS NULL",
            new { now = DateTime.UtcNow, ws = ws.ToString(), me = me.ToString(), peer = peer.ToString() });
    }

    public async Task<long> CountUnreadAsync(Guid ws, Guid me, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM direct_messages WHERE workspace_id = :ws AND receiver_id = :me AND read_at IS NULL",
            new { ws = ws.ToString(), me = me.ToString() });
    }

    public sealed record Summary(Guid PeerId, DirectMessage LastMessage, long Unread);

    public async Task<List<Summary>> ListConversationsAsync(Guid ws, Guid me, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var msgs = (await c.QueryAsync<DirectMessage>(
            $@"SELECT {Cols} FROM (
                 SELECT dm.*, ROW_NUMBER() OVER (PARTITION BY CASE WHEN dm.sender_id = :me THEN dm.receiver_id ELSE dm.sender_id END
                                                 ORDER BY dm.created_at DESC) AS rn
                 FROM direct_messages dm
                 WHERE dm.workspace_id = :ws AND (dm.sender_id = :me OR dm.receiver_id = :me))
               WHERE rn = 1", new { me = me.ToString(), ws = ws.ToString() })).AsList();
        var unread = (await c.QueryAsync<UnreadRow>(
            @"SELECT sender_id, COUNT(*) AS n FROM direct_messages
              WHERE workspace_id = :ws AND receiver_id = :me AND read_at IS NULL GROUP BY sender_id",
            new { ws = ws.ToString(), me = me.ToString() })).ToDictionary(x => Guid.Parse(x.SenderId), x => x.N);
        return msgs.Select(m =>
        {
            var peer = m.SenderId == me ? m.ReceiverId : m.SenderId;
            return new Summary(peer, m, unread.GetValueOrDefault(peer));
        }).ToList();
    }
}
