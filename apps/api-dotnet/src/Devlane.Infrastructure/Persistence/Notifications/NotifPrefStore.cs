using Dapper;
using Devlane.Application.Notifications;
using Devlane.Domain.Notifications;

namespace Devlane.Infrastructure.Persistence.Notifications;

/// <summary>Port of store.UserNotificationPreferenceStore (scoped rows; the account-level row is also handled by AccountStore).</summary>
public sealed class NotifPrefStore(IDbConnectionFactory db) : INotifPrefStore
{
    private const string Cols = @"property_change, state_change, comment_enabled, mention, issue_completed, email_property_change,
        email_state_change, email_comment, email_mention, email_issue_completed";

    /// <inheritdoc />
    public async Task<NotifPref?> GetScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct)
    {
        var sql = $"SELECT {Cols} FROM user_notification_preferences WHERE user_id = :usr";
        sql += workspaceId is null ? " AND workspace_id IS NULL" : " AND workspace_id = :ws";
        sql += projectId is null ? " AND project_id IS NULL" : " AND project_id = :proj";
        var p = new DynamicParameters();
        p.Add("usr", userId.ToString());
        if (workspaceId is not null)
        {
            p.Add("ws", workspaceId.Value.ToString());
        }
        if (projectId is not null)
        {
            p.Add("proj", projectId.Value.ToString());
        }
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<NotifPref>(sql, p);
    }

    /// <summary>Most specific row: project, else workspace, else account. Null when nothing is stored.</summary>
    public async Task<NotifPref?> ResolveAsync(Guid userId, Guid? workspaceId, Guid? projectId, CancellationToken ct)
    {
        if (projectId is not null && await GetScopedAsync(userId, workspaceId, projectId, ct) is { } p)
        {
            return p;
        }
        if (workspaceId is not null && await GetScopedAsync(userId, workspaceId, null, ct) is { } w)
        {
            return w;
        }
        return await GetScopedAsync(userId, null, null, ct);
    }

    /// <inheritdoc />
    public async Task UpsertScopedAsync(Guid userId, Guid? workspaceId, Guid? projectId, NotifPref p, CancellationToken ct)
    {
        var where = " WHERE user_id = :usr" + (workspaceId is null ? " AND workspace_id IS NULL" : " AND workspace_id = :ws")
                    + (projectId is null ? " AND project_id IS NULL" : " AND project_id = :proj");
        var args = new DynamicParameters();
        args.Add("usr", userId.ToString());
        if (workspaceId is not null)
        {
            args.Add("ws", workspaceId.Value.ToString());
        }
        if (projectId is not null)
        {
            args.Add("proj", projectId.Value.ToString());
        }
        args.Add("now", DateTime.UtcNow);
        args.Add("a", p.PropertyChange ? 1 : 0);
        args.Add("b", p.StateChange ? 1 : 0);
        args.Add("cm", p.CommentEnabled ? 1 : 0);
        args.Add("d", p.Mention ? 1 : 0);
        args.Add("e", p.IssueCompleted ? 1 : 0);
        args.Add("ea", p.EmailPropertyChange ? 1 : 0);
        args.Add("eb", p.EmailStateChange ? 1 : 0);
        args.Add("ec", p.EmailComment ? 1 : 0);
        args.Add("ed", p.EmailMention ? 1 : 0);
        args.Add("ee", p.EmailIssueCompleted ? 1 : 0);
        using var c = await db.OpenAsync(ct);
        var n = await c.ExecuteAsync(
            @"UPDATE user_notification_preferences SET property_change = :a, state_change = :b, comment_enabled = :cm, mention = :d,
                issue_completed = :e, email_property_change = :ea, email_state_change = :eb, email_comment = :ec,
                email_mention = :ed, email_issue_completed = :ee, updated_at = :now" + where, args);
        if (n > 0)
        {
            return;
        }
        args.Add("id", Guid.NewGuid().ToString());
        args.Add("wsv", workspaceId?.ToString());
        args.Add("projv", projectId?.ToString());
        await c.ExecuteAsync(
            @"INSERT INTO user_notification_preferences (id, user_id, workspace_id, project_id, property_change, state_change, comment_enabled,
                mention, issue_completed, email_property_change, email_state_change, email_comment, email_mention, email_issue_completed)
              VALUES (:id, :usr, :wsv, :projv, :a, :b, :cm, :d, :e, :ea, :eb, :ec, :ed, :ee)", args);
    }
}
