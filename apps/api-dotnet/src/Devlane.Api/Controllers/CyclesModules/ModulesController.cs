using System.Globalization;
using System.Text.Json;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.CyclesModules;
using Devlane.Api.Errors;
using Devlane.Application.CyclesModules;
using Devlane.Application.Users;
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
    public async Task<IResult> GetAllProgress([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        Json(await moduleService.ProgressBulkAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: liệt kê module của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/")]
    [CycleModuleErrors("Failed to list modules")]
    public async Task<IResult> ListModules([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        Results.Ok((await moduleService.ListAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToResponse()).ToList());

    /// <summary>API: tạo module mới.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/")]
    [CycleModuleErrors("Failed to create module", InvalidDates = "module start date must be on or before the target date")]
    public async Task<IResult> CreateModule([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateModuleRequest? body)
    {
        var b = JsonBodyGuard.Require(body);
        var name = ReqName(b.Name);
        var sd = ParseDateOnly(b.StartDate);
        var td = ParseDateOnly(b.TargetDate);
        var lead = OptUuid(b.LeadId, "lead_id");
        var members = UuidList(b.MemberIds, "member_ids");
        return Results.Json((await moduleService.CreateAsync(slug, projectId, HttpContext.Me().Id, name, b.Description, b.Status, sd, td, lead, members, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một module.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    [CycleModuleErrors("Failed to get module")]
    public async Task<IResult> GetModule(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId
    ) =>
        Results.Ok((await moduleService.GetAsync(slug, projectId, moduleId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: cập nhật module.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    [CycleModuleErrors("Failed to update module", InvalidDates = "module start date must be on or before the target date")]
    public async Task<IResult> UpdateModule(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId,
        [JsonBody(AllowEmpty = true)] UpdateModuleRequest? body
    )
    {
        var b = JsonBodyGuard.Require(body);
        var lead = OptUuid(b.LeadId, "lead_id");
        var members = b.MemberIds is null ? null : UuidList(b.MemberIds, "member_ids");
        var sd = UpdatableDate(b.StartDate, "start_date", true);
        var td = UpdatableDate(b.TargetDate, "target_date", true);
        return Results.Ok((await moduleService.UpdateAsync(slug, projectId, moduleId, HttpContext.Me().Id, b.Name, b.Description, b.Status, sd, td, b.LeadId is not null, lead, members, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá module.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/")]
    [CycleModuleErrors("Failed to delete module")]
    public async Task<IResult> DeleteModule(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId
    )
    {
        await moduleService.DeleteAsync(slug, projectId, moduleId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê issue trong module.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/")]
    [CycleModuleErrors("Failed to list module issues")]
    public async Task<IResult> ListModuleIssues(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId
    ) =>
        Results.Ok(await moduleService.ListIssueIdsAsync(slug, projectId, moduleId, HttpContext.Me().Id, HttpContext.RequestAborted));

    /// <summary>API: thêm issue vào module.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/")]
    [CycleModuleErrors("Failed to link module issue")]
    public async Task<IResult> AddIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId,
        [JsonBody] CycleModuleIssueRequest? body
    )
    {
        var iid = IssueIdBody(JsonBodyGuard.Require(body).IssueId);
        await moduleService.AddIssueAsync(slug, projectId, moduleId, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: gỡ issue khỏi module.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/issues/{issueId}/")]
    [CycleModuleErrors("Failed to unlink module issue")]
    public async Task<IResult> RemoveIssue(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId,
        [RouteGuid("Invalid issue ID")] Guid issueId
    )
    {
        await moduleService.RemoveIssueAsync(slug, projectId, moduleId, issueId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê liên kết của module.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/")]
    [CycleModuleErrors("Failed to list links")]
    public async Task<IResult> ListLinks(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId
    ) =>
        Results.Ok((await moduleService.ListLinksAsync(slug, projectId, moduleId, HttpContext.Me().Id, HttpContext.RequestAborted)).Select(x => x.ToResponse()).ToList());

    /// <summary>API: tạo liên kết cho module.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/")]
    [CycleModuleErrors("Failed to create link")]
    public async Task<IResult> CreateLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId,
        [JsonBody] CreateModuleLinkRequest? body
    )
    {
        var b = JsonBodyGuard.Require(body);
        if (string.IsNullOrEmpty(b.Url))
        {
            throw new BadBody("Invalid request", "url is required");
        }
        return Results.Json((await moduleService.CreateLinkAsync(slug, projectId, moduleId, HttpContext.Me().Id, b.Title, b.Url, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: cập nhật liên kết của module.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/{linkId}/")]
    [CycleModuleErrors("Failed to update link")]
    public async Task<IResult> UpdateLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId,
        [RouteGuid("Invalid link ID")] Guid linkId,
        [JsonBody] UpdateModuleLinkRequest? body
    )
    {
        return Results.Ok((await moduleService.UpdateLinkAsync(slug, projectId, moduleId, linkId, HttpContext.Me().Id, body?.Title, body?.Url, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá liên kết của module.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/modules/{moduleId}/links/{linkId}/")]
    [CycleModuleErrors("Failed to delete link")]
    public async Task<IResult> DeleteLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid module ID")] Guid moduleId,
        [RouteGuid("Invalid link ID")] Guid linkId
    )
    {
        await moduleService.DeleteLinkAsync(slug, projectId, moduleId, linkId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
