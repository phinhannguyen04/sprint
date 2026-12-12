using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Projects;
using Devlane.Api.Errors;
using Devlane.Application.Projects;
using Devlane.Application.Users;
using Devlane.Domain.Projects;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Controllers.Projects;

[ApiController]
[Authorize]
public sealed class ProjectMembersController(
    ProjectService projectService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê thành viên project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/members/")]
    [ProjectErrors("Failed to list members", NotFound = "Project not found")]
    public async Task<IResult> ListMembers([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        List(await projectService.ListMembersAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted), m => m.ToResponse());

    /// <summary>API: rời project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/members/leave/")]
    [ProjectErrors("Failed to leave project", NotFound = "Project not found")]
    public async Task<IResult> LeaveProject([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId)
    {
        await projectService.LeaveAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: lấy một thành viên project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/members/{pk}/")]
    [ProjectErrors("Failed to get member", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.MemberNotFound, 404, "Member not found")]
    public async Task<IResult> GetMember(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid member id")] Guid pk
    ) =>
        Results.Ok((await projectService.GetMemberAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: đổi vai trò thành viên project.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/members/{pk}/")]
    [ProjectErrors("Failed to update member", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.MemberNotFound, 404, "Member not found")]
    [ErrorResponse(ProjectError.InvalidRole, 400, "Invalid role")]
    public async Task<IResult> UpdateMember(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid member id")] Guid pk,
        [JsonBody] UpdateProjectMemberRequest? b
    )
    {
        if (b?.Role is not { } role)
        {
            return Results.Json(new { error = "Invalid request", detail = "role required" }, statusCode: 400);
        }
        return Results.Ok((await projectService.UpdateMemberRoleAsync(slug, projectId, pk, HttpContext.Me().Id, role, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: gỡ thành viên khỏi project.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/members/{pk}/")]
    [ProjectErrors("Failed to remove member", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.MemberNotFound, 404, "Member not found")]
    public async Task<IResult> DeleteMember(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid member id")] Guid pk
    )
    {
        await projectService.DeleteMemberAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
