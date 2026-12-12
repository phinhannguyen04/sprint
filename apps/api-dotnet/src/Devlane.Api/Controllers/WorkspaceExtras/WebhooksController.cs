using System.Globalization;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.WorkspaceExtras;
using Devlane.Api.Errors;
using Devlane.Application.Users;
using Devlane.Application.Webhooks;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Webhooks;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.WorkspaceExtras;

[ApiController]
[Authorize]
public sealed class WebhooksController(
    WebhookService webhookService
) : WorkspaceExtrasControllerBase
{
    /// <summary>API: liệt kê webhook.</summary>
    [HttpGet("api/workspaces/{slug}/webhooks/")]
    [WebhookErrors("Webhook request failed")]
    public async Task<IResult> ListWebhooks([FromRoute] string slug) =>
        Results.Ok((await webhookService.ListAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(w => w.ToResponse()));

    /// <summary>API: tạo webhook.</summary>
    [HttpPost("api/workspaces/{slug}/webhooks/")]
    [WebhookErrors("Webhook request failed")]
    public async Task<IResult> CreateWebhook([FromRoute] string slug, [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] WebhookRequest? b)
    {
        if (b is null)
        {
            return Invalid("invalid body");
        }
        var w = await webhookService.CreateAsync(slug, HttpContext.Me().Id, b.ToInput(), HttpContext.RequestAborted);
        // The signing secret is returned exactly once, at creation.
        return Results.Json(new Dictionary<string, object?>
        {
            ["id"] = w.Id,
            ["url"] = w.Url,
            ["secret_key"] = w.SecretKey,
            ["is_active"] = w.IsActive,
            ["project"] = w.Project,
            ["issue"] = w.Issue,
            ["module"] = w.Module,
            ["cycle"] = w.Cycle,
            ["issue_comment"] = w.IssueComment,
            ["version"] = w.Version,
            ["workspace_id"] = w.WorkspaceId,
            ["created_at"] = DateTime.SpecifyKind(w.CreatedAt, DateTimeKind.Utc),
            ["updated_at"] = DateTime.SpecifyKind(w.UpdatedAt, DateTimeKind.Utc),
        }, statusCode: 201);
    }

    /// <summary>API: cập nhật webhook.</summary>
    [HttpPatch("api/workspaces/{slug}/webhooks/{webhookId}/")]
    [WebhookErrors("Webhook request failed")]
    public async Task<IResult> UpdateWebhook(
        [FromRoute] string slug,
        [RouteGuid("Invalid webhook ID")] Guid webhookId,
        [JsonBody(IgnoreCase = true, NumbersFromStrings = true)] WebhookRequest? b
    )
    {
        if (b is null)
        {
            return Invalid("invalid body");
        }
        return Results.Ok((await webhookService.UpdateAsync(slug, HttpContext.Me().Id, webhookId, b.ToInput(), HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá webhook.</summary>
    [HttpDelete("api/workspaces/{slug}/webhooks/{webhookId}/")]
    [WebhookErrors("Webhook request failed")]
    public async Task<IResult> DeleteWebhook([FromRoute] string slug, [RouteGuid("Invalid webhook ID")] Guid webhookId)
    {
        await webhookService.DeleteAsync(slug, HttpContext.Me().Id, webhookId, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê nhật ký webhook.</summary>
    [HttpGet("api/workspaces/{slug}/webhooks/{webhookId}/logs/")]
    [WebhookErrors("Webhook request failed")]
    public async Task<IResult> ListLogs([FromRoute] string slug, [RouteGuid("Invalid webhook ID")] Guid webhookId)
    {
        return Results.Ok((await webhookService.ListLogsAsync(slug, HttpContext.Me().Id, webhookId, HttpContext.RequestAborted)).Select(l => l.ToResponse()));
    }
}
