using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Projects;
using Devlane.Api.Errors;
using Devlane.Application.Common;
using Devlane.Application.Projects;
using Devlane.Application.Users;
using Devlane.Domain.Projects;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.Projects;

[ApiController]
[Authorize]
public sealed class ProjectsController(
    ProjectService projectService,
    StateService stateService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê project của workspace.</summary>
    [HttpGet("api/workspaces/{slug}/projects/")]
    [ProjectErrors("Failed to list projects", NotFound = "Workspace not found")]
    public async Task<IResult> ListProjects([FromRoute] string slug) =>
        List(await projectService.ListByWorkspaceAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), p => p.ToResponse());

    /// <summary>API: liệt kê project đã lưu trữ.</summary>
    [HttpGet("api/workspaces/{slug}/archived-projects/")]
    [ProjectErrors("Failed to list archived projects", NotFound = "Workspace not found")]
    public async Task<IResult> ListArchivedProjects([FromRoute] string slug) =>
        List(await projectService.ListArchivedAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), p => p.ToResponse());

    /// <summary>API: tạo project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/")]
    [ProjectErrors("Failed to create project", NotFound = "Workspace not found")]
    [ErrorResponse(ProjectError.IdentifierTooLong, 400, "project identifier must be at most 7 characters")]
    public async Task<IResult> CreateProject([FromRoute] string slug, [JsonBody] CreateProjectRequest? b)
    {
        if (b is null || string.IsNullOrEmpty(b.Name))
        {
            return Results.Json(new { error = "Invalid request", detail = b is null ? "invalid JSON" : "name is required" }, statusCode: 400);
        }
        var name = b.Name;
        var patch = ReadPatch(b);
        if (patch.Network is { } n && n != ProjectNetwork.Public && n != ProjectNetwork.Secret)
        {
            return Err(400, "network must be public or secret");
        }
        var uid = HttpContext.Me().Id;
        var p = await projectService.CreateAsync(slug, name, b.Identifier ?? "", uid, HttpContext.RequestAborted);
        try
        {
            await stateService.EnsureDefaultStatesAsync(slug, p.Id, uid, HttpContext.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* best-effort */ }
        if (HasExtras(patch))
        {
            try
            {
                return Results.Json((await projectService.UpdateAsync(slug, p.Id, uid, patch, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
            }
            catch (ServiceException<ProjectError> e) when (e.Code == ProjectError.InvalidNetwork)
            {
                return Err(400, "network must be public or secret");
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* follow-up update failed: return the base project */ }
        }
        return Results.Json(p.ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/")]
    [ProjectErrors("Failed to get project", NotFound = "Project not found")]
    public async Task<IResult> GetProject([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        Results.Ok((await projectService.GetAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: cập nhật project.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/")]
    [ProjectErrors("Failed to update project", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.IdentifierTooLong, 400, "project identifier must be at most 7 characters")]
    [ErrorResponse(ProjectError.InvalidNetwork, 400, "network must be public or secret")]
    [ErrorResponse(ProjectError.InvalidArchiveIn, 400, "archive_in must be zero or a positive number of months")]
    [ErrorResponse(ProjectError.InvalidCloseIn, 400, "close_in must be zero or a positive number of months")]
    public async Task<IResult> UpdateProject([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] UpdateProjectRequest? b)
    {
        if (b is null)
        {
            return Results.Json(new { error = "Invalid request body", detail = "invalid JSON" }, statusCode: 400);
        }
        var patch = ReadPatch(b);
        return Results.Ok((await projectService.UpdateAsync(slug, projectId, HttpContext.Me().Id, patch, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá project.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/")]
    [ProjectErrors("Failed to delete project", NotFound = "Project not found")]
    public async Task<IResult> DeleteProject([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        await projectService.DeleteAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lưu trữ project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/archive/")]
    [ProjectErrors("Failed to update project", NotFound = "Project not found")]
    public Task<IResult> ArchiveProject([FromRoute] string slug, [FromRoute] string projectId) =>
        SetArchived(slug, projectId, true, projectService, HttpContext);

    /// <summary>API: bỏ lưu trữ project.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/archive/")]
    [ProjectErrors("Failed to update project", NotFound = "Project not found")]
    public Task<IResult> UnarchiveProject([FromRoute] string slug, [FromRoute] string projectId) =>
        SetArchived(slug, projectId, false, projectService, HttpContext);
}
