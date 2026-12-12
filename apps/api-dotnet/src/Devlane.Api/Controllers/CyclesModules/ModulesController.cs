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
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules-progress/")]
    public Task<IResult> GetAllProgress([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : Json(await moduleService.ProgressBulkAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)), "Failed to load module progress");

    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/")]
    public Task<IResult> ListModules([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : Results.Ok((await moduleService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToJson()).ToList()), "Failed to list modules");

    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/")]
    public Task<IResult> CreateModule([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            var b = await Required(HttpContext);
            var name = ReqName(b);
            var desc = b.Str("description"); var status = b.Str("status");
            var sd = ParseDateOnly(b.Str("start_date")); var td = ParseDateOnly(b.Str("target_date"));
            var lead = OptUuid(b, "lead_id");
            var members = UuidList(b, "member_ids");
            HttpContext.Items["cm.datemsg"] = "module start date must be on or before the target date";
            return Results.Json((await moduleService.CreateAsync(slug, pid, HttpContext.Me().Id, name, desc, status, sd, td, lead, members, HttpContext.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create module");

    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    public Task<IResult> GetModule(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(moduleId, "module ID", out var mid, out e) ? e!
        : Results.Ok((await moduleService.GetAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()), "Failed to get module");

    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    public Task<IResult> UpdateModule(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            var b = await Optional(HttpContext);
            var name = b.Str("name"); var desc = b.Str("description"); var status = b.Str("status");
            var leadSet = b.Str("lead_id") is not null;
            var lead = OptUuid(b, "lead_id");
            var hasMembers = b.Root.TryGetProperty("member_ids", out var mv) && mv.ValueKind != JsonValueKind.Null;
            var members = hasMembers ? UuidList(b, "member_ids") : null;
            var sd = UpdatableDate(b, "start_date", true); var td = UpdatableDate(b, "target_date", true);
            HttpContext.Items["cm.datemsg"] = "module start date must be on or before the target date";
            return Results.Ok((await moduleService.UpdateAsync(slug, pid, mid, HttpContext.Me().Id, name, desc, status, sd, td, leadSet, lead, members, HttpContext.RequestAborted)).ToJson());
        }, "Failed to update module");

    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    public Task<IResult> DeleteModule(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            await moduleService.DeleteAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete module");

    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/")]
    public Task<IResult> ListModuleIssues(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(moduleId, "module ID", out var mid, out e) ? e!
        : Results.Ok(await moduleService.ListIssueIdsAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted)), "Failed to list module issues");

    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/")]
    public Task<IResult> AddIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            var iid = IssueIdBody(await Required(HttpContext));
            await moduleService.AddIssueAsync(slug, pid, mid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to link module issue");

    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/{issueId}/")]
    public Task<IResult> RemoveIssue(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId,
        [FromRoute] string issueId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            if (!Id(issueId, "issue ID", out var iid, out e)) return e!;
            await moduleService.RemoveIssueAsync(slug, pid, mid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to unlink module issue");

    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/")]
    public Task<IResult> ListLinks(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        Run(HttpContext, async () =>
        !Id(projectId, "project ID", out var pid, out var e) ? e!
        : !Id(moduleId, "module ID", out var mid, out e) ? e!
        : Results.Ok((await moduleService.ListLinksAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToJson()).ToList()), "Failed to list links");

    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/")]
    public Task<IResult> CreateLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            var b = await Required(HttpContext);
            var title = b.Str("title");
            var url = b.Str("url");
            if (string.IsNullOrEmpty(url)) throw new BadBody("Invalid request", "Key: 'URL' Error:Field validation for 'URL' failed on the 'required' tag");
            return Results.Json((await moduleService.CreateLinkAsync(slug, pid, mid, HttpContext.Me().Id, title, url, HttpContext.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create link");

    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/{linkId}/")]
    public Task<IResult> UpdateLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId,
        [FromRoute] string linkId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            if (!Id(linkId, "link ID", out var lid, out e)) return e!;
            var b = await Body.ReadAsync(HttpContext); // Go ignores bind errors here
            var title = b?.TryStr("title"); var url = b?.TryStr("url");
            return Results.Ok((await moduleService.UpdateLinkAsync(slug, pid, mid, lid, HttpContext.Me().Id, title, url, HttpContext.RequestAborted)).ToJson());
        }, "Failed to update link");

    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/{linkId}/")]
    public Task<IResult> DeleteLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string moduleId,
        [FromRoute] string linkId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            if (!Id(linkId, "link ID", out var lid, out e)) return e!;
            await moduleService.DeleteLinkAsync(slug, pid, mid, lid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete link");
}
