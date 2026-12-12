using Dapper;
using Devlane.Application.Webhooks;
using Devlane.Infrastructure.Persistence;

namespace Devlane.Infrastructure.Webhooks;

public sealed class DbWebhookLogSink(IDbConnectionFactory db) : IWebhookLogSink
{
    /// <inheritdoc />
    public async Task WriteAsync(WebhookDeliveryRecord r, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO webhook_logs (id, webhook_id, workspace_id, event_type, request_method, request_headers, request_body, response_status,
                    response_headers, response_body, retry_count)
              VALUES (:p_id, :p_wh, :p_ws, :p_event, 'POST', :p_rh, :p_rb, :p_status, :p_resph, :p_respb, :p_retry)",
            new
            {
                p_id = Guid.NewGuid().ToString(),
                p_wh = r.WebhookId,
                p_ws = r.WorkspaceId,
                p_event = r.EventType,
                p_rh = new ClobParam(r.RequestHeaders),
                p_rb = new ClobParam(r.RequestBody),
                p_status = new ClobParam(r.ResponseStatus),
                p_resph = new ClobParam(r.ResponseHeaders),
                p_respb = new ClobParam(r.ResponseBody),
                p_retry = r.RetryCount,
            });
    }
}
