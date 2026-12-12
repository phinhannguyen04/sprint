using Dapper;
using Devlane.Application.Notifications;
using Devlane.Domain.Notifications;

namespace Devlane.Infrastructure.Persistence.Notifications;

/// <summary>Truy cập dữ liệu tin nhắn trực tiếp.</summary>
public sealed class DirectMessageStore(IDbConnectionFactory db) : IDirectMessageStore
{
    private const string Cols = "id, workspace_id, sender_id, receiver_id, body, read_at, created_at, updated_at";

    /// <inheritdoc />
    public async Task CreateAsync(DirectMessage m, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        m.Id = m.Id == Guid.Empty ? Guid.NewGuid() : m.Id;
        await c.ExecuteAsync(
            "INSERT INTO direct_messages (id, workspace_id, sender_id, receiver_id, body) VALUES (:id, :ws, :s, :r, :body)",
            new { id = m.Id.ToString(), ws = m.WorkspaceId.ToString(), s = m.SenderId.ToString(), r = m.ReceiverId.ToString(), body = new ClobParam(m.Body) });
        var fresh = await c.QuerySingleAsync<DirectMessage>($"SELECT {Cols} FROM direct_messages WHERE id = :id", new { id = m.Id.ToString() });
        m.CreatedAt = fresh.CreatedAt;
        m.UpdatedAt = fresh.UpdatedAt;
    }

    /// <inheritdoc />
    public async Task<List<DirectMessage>> ListBetweenAsync(Guid ws, Guid a, Guid b, DateTime? after, int limit, CancellationToken ct)
    {
        var sql = $@"SELECT {Cols} FROM direct_messages WHERE workspace_id = :ws
                     AND ((sender_id = :a AND receiver_id = :b) OR (sender_id = :b AND receiver_id = :a))";
        if (after is not null)
        {
            sql += " AND created_at > :after";
        }
        sql += " ORDER BY created_at DESC FETCH FIRST :lim ROWS ONLY";
        var p = new DynamicParameters();
        p.Add("ws", ws.ToString());
        p.Add("a", a.ToString());
        p.Add("b", b.ToString());
        if (after is not null)
        {
            p.Add("after", after.Value);
        }
        p.Add("lim", limit);
        using var c = await db.OpenAsync(ct);
        var list = (await c.QueryAsync<DirectMessage>(sql, p)).AsList();
        list.Reverse();
        return list;
    }

    /// <inheritdoc />
    public async Task MarkThreadReadAsync(Guid ws, Guid me, Guid peer, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"UPDATE direct_messages SET read_at = :now, updated_at = :now
              WHERE workspace_id = :ws AND receiver_id = :me AND sender_id = :peer AND read_at IS NULL",
            new { now = DateTime.UtcNow, ws = ws.ToString(), me = me.ToString(), peer = peer.ToString() });
    }

    /// <inheritdoc />
    public async Task<long> CountUnreadAsync(Guid ws, Guid me, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM direct_messages WHERE workspace_id = :ws AND receiver_id = :me AND read_at IS NULL",
            new { ws = ws.ToString(), me = me.ToString() });
    }

    /// <inheritdoc />
    public async Task<List<ConversationSummary>> ListConversationsAsync(Guid ws, Guid me, CancellationToken ct)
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
            return new ConversationSummary(peer, m, unread.GetValueOrDefault(peer));
        }).ToList();
    }
}
