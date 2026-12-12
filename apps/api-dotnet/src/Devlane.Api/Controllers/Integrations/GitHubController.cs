using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Devlane.Application.Integrations.GitHub;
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
    public Task<IResult> ListRepositories([FromRoute] string slug) =>
        Run(HttpContext, async () =>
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
        });

    /// <summary>API: lấy cấu hình đồng bộ GitHub của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    public Task<IResult> GetSync([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project id"));
        }
        return Run(HttpContext, async () =>
        {
            var (sync, repo) = await integrationService.GetSyncAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.Ok(new Dictionary<string, object?> { ["sync"] = sync.ToJson(), ["repository"] = repo?.ToJson() });
        });
    }

    /// <summary>API: liên kết repository GitHub với project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    public async Task<IResult> CreateSync([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project id");
        }
        var b = await ReadObject(HttpContext);
        if (b is null)
        {
            return Bad("invalid JSON body");
        }
        long rid = 0;
        string owner = "", name = "", url = "";
        try
        {
            if (b["github_repository_id"] is { } r)
            {
                rid = r.GetValue<long>();
            }
            if (b["owner"] is { } o)
            {
                owner = o.GetValue<string>();
            }
            if (b["name"] is { } n)
            {
                name = n.GetValue<string>();
            }
            if (b["url"] is { } u)
            {
                url = u.GetValue<string>();
            }
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException)
        {
            return Bad("json: cannot unmarshal into Go struct field");
        }
        if (rid == 0)
        {
            return Bad("Key: 'githubCreateSyncRequest.GithubRepositoryID' Error:Field validation for 'GithubRepositoryID' failed on the 'required' tag");
        }
        if (owner == "")
        {
            return Bad("Key: 'githubCreateSyncRequest.Owner' Error:Field validation for 'Owner' failed on the 'required' tag");
        }
        if (name == "")
        {
            return Bad("Key: 'githubCreateSyncRequest.Name' Error:Field validation for 'Name' failed on the 'required' tag");
        }
        return await Run(HttpContext, async () =>
        {
            var (sync, repo) = await integrationService.CreateSyncAsync(slug, pid, HttpContext.Me().Id, rid, owner, name, url, HttpContext.RequestAborted);
            return Results.Json(new Dictionary<string, object?> { ["sync"] = sync.ToJson(), ["repository"] = repo.ToJson() }, statusCode: 201);
        });
    }

    /// <summary>API: cập nhật cấu hình đồng bộ.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    public async Task<IResult> UpdateSync([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project id");
        }
        var b = await ReadObject(HttpContext);
        if (b is null)
        {
            return Bad("invalid JSON body");
        }
        bool? al = null, ac = null;
        Guid? ip = null, done = null;
        try
        {
            if (b["auto_link"] is { } a)
            {
                al = a.GetValue<bool>();
            }
            if (b["auto_close_on_merge"] is { } d)
            {
                ac = d.GetValue<bool>();
            }
            Guid? St(string k)
            {
                if (b[k] is not { } n)
                {
                    return null;
                }
                var v = n.GetValue<string>().Trim();
                if (v == "")
                {
                    return Guid.Empty;
                }
                return Guid.TryParse(v, out var g) ? g : null; // invalid ids are ignored, like Go
            }
            ip = St("in_progress_state_id");
            done = St("done_state_id");
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException)
        {
            return Bad("json: cannot unmarshal into Go struct field");
        }
        return await Run(HttpContext, async () => Results.Ok((await integrationService.UpdateSyncAsync(slug, pid, HttpContext.Me().Id, al, ac, ip, done, HttpContext.RequestAborted)).ToJson()));
    }

    /// <summary>API: gỡ liên kết repository.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/integrations/github/sync/")]
    public Task<IResult> DeleteSync([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project id"));
        }
        return Run(HttpContext, async () =>
{
    await integrationService.DeleteSyncAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
    return Results.NoContent();
});
    }

    /// <summary>API: liệt kê liên kết GitHub của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/")]
    public Task<IResult> ListLinks(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project id"));
        }
        if (!Guid.TryParse(pk, out var iid))
        {
            return Task.FromResult(Err(400, "Invalid issue id"));
        }
        return Run(HttpContext, async () => Results.Ok((await integrationService.ListLinksAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(l => l.ToJson()).ToList()));
    }

    /// <summary>API: gắn pull request vào issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/")]
    public async Task<IResult> CreateLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project id");
        }
        if (!Guid.TryParse(pk, out var iid))
        {
            return Err(400, "Invalid issue id");
        }
        var b = await ReadObject(HttpContext);
        if (b is null)
        {
            return Bad("invalid JSON body");
        }
        string url;
        try
        {
            url = b["url"] is { } u ? u.GetValue<string>() : "";
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException)
        {
            return Bad("json: cannot unmarshal into Go struct field");
        }
        if (url == "")
        {
            return Bad("Key: 'githubCreateIssueLinkRequest.URL' Error:Field validation for 'URL' failed on the 'required' tag");
        }
        return await Run(HttpContext, async () => Results.Json((await integrationService.CreateLinkFromUrlAsync(slug, pid, iid, HttpContext.Me().Id, url, HttpContext.RequestAborted)).ToJson(), statusCode: 201));
    }

    /// <summary>API: gỡ liên kết GitHub khỏi issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/integrations/github/links/{linkId}/")]
    public Task<IResult> DeleteLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk,
        [FromRoute] string linkId
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project id"));
        }
        if (!Guid.TryParse(pk, out var iid))
        {
            return Task.FromResult(Err(400, "Invalid issue id"));
        }
        if (!Guid.TryParse(linkId, out var lid))
        {
            return Task.FromResult(Err(400, "Invalid link id"));
        }
        return Run(HttpContext, async () =>
{
    await integrationService.DeleteLinkAsync(slug, pid, iid, lid, HttpContext.Me().Id, HttpContext.RequestAborted);
    return Results.NoContent();
});
    }

    /// <summary>API: lấy tổng hợp pull request cho nhiều issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/integrations/github/issue-summary/")]
    public Task<IResult> GetIssueSummary([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Task.FromResult(Err(400, "Invalid project id"));
        }
        var idsParam = ((string?)Request.Query["ids"] ?? "").Trim();
        if (idsParam == "")
        {
            return Task.FromResult(Results.Ok(new { summary = new Dictionary<string, object?>() }));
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
                return Task.FromResult(Results.Json(new { error = "Invalid id in ids list", detail = p }, statusCode: 400));
            }
            ids.Add(g);
        }
        return Run(HttpContext, async () =>
        {
            var o = await integrationService.IssueSummaryAsync(slug, pid, ids, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.Ok(new { summary = o.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value.ToJson()) });
        });
    }
}
