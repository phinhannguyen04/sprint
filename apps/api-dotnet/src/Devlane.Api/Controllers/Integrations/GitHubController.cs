using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Integrations;
using Devlane.Api.Errors;
using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Devlane.Application.Integrations.GitHub;
using Devlane.Application.Users;
using Devlane.Application.Webhooks;
using Devlane.Domain.Integrations;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Integrations;

[ApiController]
[Authorize]
public sealed class GitHubController(
    IntegrationService integrationService
) : IntegrationsControllerBase
{
    /// <summary>API: liệt kê repository GitHub.</summary>
    [HttpGet("api/workspaces/{slug}/integrations/github/repositories/")]
    [IntegrationErrors]
    public async Task<IResult> ListRepositories([FromRoute] string slug)
    {
        _ = int.TryParse(Request.Query["page"], out var page);
        if (page == 0 && !Request.Query.ContainsKey("page"))
        {
            page = 1;
        }
        _ = int.TryParse(Request.Query["per_page"], out var perPage);
        if (perPage == 0 && !Request.Query.ContainsKey("per_page"))
        {
            perPage = 30;
        }
        var (repos, total) = await integrationService.ListRepositoriesAsync(slug, HttpContext.Me().Id, page, perPage, HttpContext.RequestAborted);
        return Results.Ok(new Dictionary<string, object?> { ["total_count"] = total, ["page"] = page, ["per_page"] = perPage, ["repositories"] = repos });
    }

    /// <summary>API: lấy cấu hình đồng bộ GitHub của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    [IntegrationErrors]
    public async Task<IResult> GetSync([FromRoute] string slug, [RouteGuid("Invalid project id")] Guid projectId)
    {
        var (sync, repo) = await integrationService.GetSyncAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.Ok(new Dictionary<string, object?> { ["sync"] = sync.ToResponse(), ["repository"] = repo?.ToResponse() });
    }

    /// <summary>API: liên kết repository GitHub với project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    [IntegrationErrors]
    public async Task<IResult> CreateSync([FromRoute] string slug, [RouteGuid("Invalid project id")] Guid projectId, [JsonBody(IgnoreCase = true)] CreateSyncRequest? body)
    {
        if (body is null)
        {
            return Bad("invalid JSON body");
        }
        var rid = body.GithubRepositoryId ?? 0;
        var owner = body.Owner ?? "";
        var name = body.Name ?? "";
        if (rid == 0)
        {
            return Bad("github_repository_id is required");
        }
        if (owner == "")
        {
            return Bad("owner is required");
        }
        if (name == "")
        {
            return Bad("name is required");
        }
        var (sync, repo) = await integrationService.CreateSyncAsync(slug, projectId, HttpContext.Me().Id, rid, owner, name, body.Url ?? "", HttpContext.RequestAborted);
        return Results.Json(new Dictionary<string, object?> { ["sync"] = sync.ToResponse(), ["repository"] = repo.ToResponse() }, statusCode: 201);
    }

    /// <summary>API: cập nhật cấu hình đồng bộ.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    [IntegrationErrors]
    public async Task<IResult> UpdateSync([FromRoute] string slug, [RouteGuid("Invalid project id")] Guid projectId, [JsonBody(IgnoreCase = true)] UpdateSyncRequest? body)
    {
        if (body is null)
        {
            return Bad("invalid JSON body");
        }
        // Absent keeps the state, "" clears it, an invalid id is ignored.
        static Guid? StateId(string? raw)
        {
            var v = raw?.Trim();
            if (v is null)
            {
                return null;
            }
            if (v == "")
            {
                return Guid.Empty;
            }
            return Guid.TryParse(v, out var g) ? g : null;
        }
        var sync = await integrationService.UpdateSyncAsync(slug, projectId, HttpContext.Me().Id, body.AutoLink, body.AutoCloseOnMerge, StateId(body.InProgressStateId), StateId(body.DoneStateId), HttpContext.RequestAborted);
        return Results.Ok(sync.ToResponse());
    }

    /// <summary>API: gỡ liên kết repository.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    [IntegrationErrors]
    public async Task<IResult> DeleteSync([FromRoute] string slug, [RouteGuid("Invalid project id")] Guid projectId)
    {
        await integrationService.DeleteSyncAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê liên kết GitHub của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/")]
    [IntegrationErrors]
    public async Task<IResult> ListLinks(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk
    )
    {
        return Results.Ok((await integrationService.ListLinksAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(l => l.ToResponse()).ToList());
    }

    /// <summary>API: gắn pull request vào issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/")]
    [IntegrationErrors]
    public async Task<IResult> CreateLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk,
        [JsonBody(IgnoreCase = true)] CreatePullRequestLinkRequest? body
    )
    {
        if (body is null)
        {
            return Bad("invalid JSON body");
        }
        if (string.IsNullOrEmpty(body.Url))
        {
            return Bad("url is required");
        }
        return Results.Json((await integrationService.CreateLinkFromUrlAsync(slug, projectId, pk, HttpContext.Me().Id, body.Url, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: gỡ liên kết GitHub khỏi issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/{linkId}/")]
    [IntegrationErrors]
    public async Task<IResult> DeleteLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project id")] Guid projectId,
        [RouteGuid("Invalid issue id")] Guid pk,
        [RouteGuid("Invalid link id")] Guid linkId
    )
    {
        await integrationService.DeleteLinkAsync(slug, projectId, pk, linkId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lấy tổng hợp pull request cho nhiều issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/integrations/github/issue-summary/")]
    [IntegrationErrors]
    public async Task<IResult> GetIssueSummary([FromRoute] string slug, [RouteGuid("Invalid project id")] Guid projectId)
    {
        var idsParam = ((string?)Request.Query["ids"] ?? "").Trim();
        if (idsParam == "")
        {
            return Results.Ok(new { summary = new Dictionary<string, object?>() });
        }
        var ids = new List<Guid>();
        foreach (var part in idsParam.Split(','))
        {
            var p = part.Trim();
            if (p == "")
            {
                continue;
            }
            if (!Guid.TryParse(p, out var g))
            {
                return Results.Json(new { error = "Invalid id in ids list", detail = p }, statusCode: 400);
            }
            ids.Add(g);
        }
        var o = await integrationService.IssueSummaryAsync(slug, projectId, ids, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.Ok(new { summary = o.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value) });
    }
}
