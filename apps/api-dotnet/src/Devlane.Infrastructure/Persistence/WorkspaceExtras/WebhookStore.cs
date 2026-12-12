using Dapper;
using Devlane.Application.Webhooks;
using Devlane.Application.WorkspaceExtras;
using Devlane.Domain.Webhooks;

namespace Devlane.Infrastructure.Persistence.WorkspaceExtras;

/// <summary>Port of store.WebhookStore (CRUD + logs; delivery is handled elsewhere).</summary>
public sealed class WebhookStore(IDbConnectionFactory db) : IWebhookStore
{
    private const string Cols = @"id, url, secret_key, is_active, project, issue, module, cycle, issue_comment, is_internal, version,
        workspace_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task CreateAsync(Webhook w, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO webhooks (id, url, secret_key, is_active, project, issue, module, cycle, issue_comment, is_internal, version,
                                    workspace_id, created_by_id, updated_by_id)
              VALUES (:id, :p_url, :p_secret, :p_active, :p_project, :p_issue, :p_module, :p_cycle, :p_comment, 0, :p_version, :ws, :cb, :cb)",
            new
            {
                id = w.Id.ToString(),
                p_url = w.Url,
                p_secret = w.SecretKey,
                p_active = w.IsActive ? 1 : 0,
                p_project = w.Project ? 1 : 0,
                p_issue = w.Issue ? 1 : 0,
                p_module = w.Module ? 1 : 0,
                p_cycle = w.Cycle ? 1 : 0,
                p_comment = w.IssueComment ? 1 : 0,
                p_version = w.Version,
                ws = w.WorkspaceId.ToString(),
                cb = w.CreatedById?.ToString(),
            });
        var fresh = await c.QuerySingleAsync<Webhook>($"SELECT {Cols} FROM webhooks WHERE id = :id", new { id = w.Id.ToString() });
        w.CreatedAt = fresh.CreatedAt;
        w.UpdatedAt = fresh.UpdatedAt;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Webhook>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Webhook>(
            $"SELECT {Cols} FROM webhooks WHERE workspace_id = :w AND deleted_at IS NULL ORDER BY created_at DESC",
            new { w = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<Webhook?> GetByIdAsync(Guid workspaceId, Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Webhook>(
            $"SELECT {Cols} FROM webhooks WHERE id = :id AND workspace_id = :w AND deleted_at IS NULL",
            new { id = id.ToString(), w = workspaceId.ToString() });
    }

    /// <inheritdoc />
    public async Task UpdateAsync(Webhook w, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        w.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE webhooks SET url = :p_url, is_active = :p_active, project = :p_project, issue = :p_issue, module = :p_module, cycle = :p_cycle,
                     issue_comment = :p_comment, updated_at = :now, updated_by_id = :ub WHERE id = :id",
            new
            {
                p_url = w.Url,
                p_active = w.IsActive ? 1 : 0,
                p_project = w.Project ? 1 : 0,
                p_issue = w.Issue ? 1 : 0,
                p_module = w.Module ? 1 : 0,
                p_cycle = w.Cycle ? 1 : 0,
                p_comment = w.IssueComment ? 1 : 0,
                now = w.UpdatedAt,
                ub = w.UpdatedById?.ToString(),
                id = w.Id.ToString(),
            });
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid workspaceId, Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE webhooks SET deleted_at = :now WHERE id = :id AND workspace_id = :w AND deleted_at IS NULL",
            new { now = DateTime.UtcNow, id = id.ToString(), w = workspaceId.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WebhookLog>> ListLogsAsync(Guid webhookId, int limit, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<WebhookLog>(
            @"SELECT id, webhook_id, workspace_id, event_type, request_method, request_headers, request_body, response_status,
                     response_headers, response_body, retry_count, created_at, updated_at
              FROM webhook_logs WHERE webhook_id = :id ORDER BY created_at DESC FETCH FIRST :n ROWS ONLY",
            new { id = webhookId.ToString(), n = limit })).AsList();
    }

    /// <summary><paramref name="eventName"/> is used as a column name, so only the known event columns are accepted.</summary>
    public async Task<IReadOnlyList<WebhookTarget>> ListActiveForEventAsync(Guid workspaceId, string eventName, CancellationToken ct)
    {
        if (eventName is not ("project" or "issue" or "module" or "cycle" or "issue_comment"))
        {
            return [];
        }
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<WebhookTarget>(
            $"SELECT id, url, secret_key FROM webhooks WHERE workspace_id = :p_ws AND deleted_at IS NULL AND is_active = 1 AND {eventName} = 1",
            new { p_ws = workspaceId.ToString() })).AsList();
    }
}
