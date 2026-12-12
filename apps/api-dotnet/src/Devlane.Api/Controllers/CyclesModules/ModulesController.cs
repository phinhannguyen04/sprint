using Devlane.Api.Errors;
using System.Globalization;
using System.Text.Json;
using Devlane.Api.Common;
using Devlane.Application.CyclesModules;
using Devlane.Domain.CyclesModules;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.CyclesModules;

[ApiController]
[Authorize]
public sealed class ModulesController(
    ModuleService moduleService
) : CyclesModulesControllerBase
{
    /// <summary>API: lấy tiến độ của tất cả module.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules-progress/")]
    [CycleModuleErrors("Failed to load module progress")]
    public async Task<IResult> GetAllProgress([FromRoute] string slug, [FromRoute] string projectId) =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : Json(await moduleService.ProgressBulkAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: liệt kê module của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/")]
    [CycleModuleErrors("Failed to list modules")]
    public async Task<IResult> ListModules([FromRoute] string slug, [FromRoute] string projectId) =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : Results.Ok((await moduleService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToJson()).ToList());

    /// <summary>API: tạo module mới.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/")]
    [CycleModuleErrors("Failed to create module", InvalidDates = "module start date must be on or before the target date")]
    public async Task<IResult> CreateModule([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        var b = await Required(HttpContext);
        var name = ReqName(b);
        var desc = b.Str("description");
        var status = b.Str("status");
        var sd = ParseDateOnly(b.Str("start_date"));
        var td = ParseDateOnly(b.Str("target_date"));
        var lead = OptUuid(b, "lead_id");
        var members = UuidList(b, "member_ids");
        return Results.Json((await moduleService.CreateAsync(slug, pid, HttpContext.Me().Id, name, desc, status, sd, td, lead, members, HttpContext.RequestAborted)).ToJson(), statusCode: 201);
    }

    /// <summary>API: lấy một module.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    [CycleModuleErrors("Failed to get module")]
    public async Task<IResult> GetModule(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(moduleId, "module ID", out var mid, out e) ? e!
        : Results.Ok((await moduleService.GetAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());

    /// <summary>API: cập nhật module.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    [CycleModuleErrors("Failed to update module", InvalidDates = "module start date must be on or before the target date")]
    public async Task<IResult> UpdateModule(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    )
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        if (!Id(moduleId, "module ID", out var mid, out e))
        {
            return e!;
        }
        var b = await Optional(HttpContext);
        var name = b.Str("name");
        var desc = b.Str("description");
        var status = b.Str("status");
        var leadSet = b.Str("lead_id") is not null;
        var lead = OptUuid(b, "lead_id");
        var hasMembers = b.Root.TryGetProperty("member_ids", out var mv) && mv.ValueKind != JsonValueKind.Null;
        var members = hasMembers ? UuidList(b, "member_ids") : null;
        var sd = UpdatableDate(b, "start_date", true);
        var td = UpdatableDate(b, "target_date", true);
        return Results.Ok((await moduleService.UpdateAsync(slug, pid, mid, HttpContext.Me().Id, name, desc, status, sd, td, leadSet, lead, members, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: xoá module.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    [CycleModuleErrors("Failed to delete module")]
    public async Task<IResult> DeleteModule(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    )
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        if (!Id(moduleId, "module ID", out var mid, out e))
        {
            return e!;
        }
        await moduleService.DeleteAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê issue trong module.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/")]
    [CycleModuleErrors("Failed to list module issues")]
    public async Task<IResult> ListModuleIssues(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(moduleId, "module ID", out var mid, out e) ? e!
        : Results.Ok(await moduleService.ListIssueIdsAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: thêm issue vào module.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/")]
    [CycleModuleErrors("Failed to link module issue")]
    public async Task<IResult> AddIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    )
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        if (!Id(moduleId, "module ID", out var mid, out e))
        {
            return e!;
        }
        var iid = IssueIdBody(await Required(HttpContext));
        await moduleService.AddIssueAsync(slug, pid, mid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: gỡ issue khỏi module.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/{issueId}/")]
    [CycleModuleErrors("Failed to unlink module issue")]
    public async Task<IResult> RemoveIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId,
        [FromRoute] string issueId
    )
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        if (!Id(moduleId, "module ID", out var mid, out e))
        {
            return e!;
        }
        if (!Id(issueId, "issue ID", out var iid, out e))
        {
            return e!;
        }
        await moduleService.RemoveIssueAsync(slug, pid, mid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê liên kết của module.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/")]
    [CycleModuleErrors("Failed to list links")]
    public async Task<IResult> ListLinks(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(moduleId, "module ID", out var mid, out e) ? e!
        : Results.Ok((await moduleService.ListLinksAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToJson()).ToList());

    /// <summary>API: tạo liên kết cho module.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/")]
    [CycleModuleErrors("Failed to create link")]
    public async Task<IResult> CreateLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    )
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        if (!Id(moduleId, "module ID", out var mid, out e))
        {
            return e!;
        }
        var b = await Required(HttpContext);
        var title = b.Str("title");
        var url = b.Str("url");
        if (string.IsNullOrEmpty(url))
        {
            throw new BadBody("Invalid request", "Key: 'URL' Error:Field validation for 'URL' failed on the 'required' tag");
        }
        return Results.Json((await moduleService.CreateLinkAsync(slug, pid, mid, HttpContext.Me().Id, title, url, HttpContext.RequestAborted)).ToJson(), statusCode: 201);
    }

    /// <summary>API: cập nhật liên kết của module.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/{linkId}/")]
    [CycleModuleErrors("Failed to update link")]
    public async Task<IResult> UpdateLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId,
        [FromRoute] string linkId
    )
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        if (!Id(moduleId, "module ID", out var mid, out e))
        {
            return e!;
        }
        if (!Id(linkId, "link ID", out var lid, out e))
        {
            return e!;
        }
        var b = await Body.ReadAsync(HttpContext); // Go ignores bind errors here
        var title = b?.TryStr("title");
        var url = b?.TryStr("url");
        return Results.Ok((await moduleService.UpdateLinkAsync(slug, pid, mid, lid, HttpContext.Me().Id, title, url, HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: xoá liên kết của module.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/{linkId}/")]
    [CycleModuleErrors("Failed to delete link")]
    public async Task<IResult> DeleteLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId,
        [FromRoute] string linkId
    )
    {
        if (!Id(projectId, "project ID", out var pid, out var e))
        {
            return e!;
        }
        if (!Id(moduleId, "module ID", out var mid, out e))
        {
            return e!;
        }
        if (!Id(linkId, "link ID", out var lid, out e))
        {
            return e!;
        }
        await moduleService.DeleteLinkAsync(slug, pid, mid, lid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
