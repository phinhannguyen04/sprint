using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Common;
using Devlane.Application.Projects;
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
    public Task<IResult> ListMembers([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : List(await projectService.ListMembersAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted), m => m.ToJson()),
        "Failed to list members", Nf("Project not found"));

    /// <summary>API: rời project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/members/leave/")]
    public Task<IResult> LeaveProject([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            await projectService.LeaveAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to leave project", Nf("Project not found"));

    /// <summary>API: lấy một thành viên project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/members/{pk}/")]
    public Task<IResult> GetMember(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(async () =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : !Guid.TryParse(pk, out var mid) ? Err(400, "Invalid member id")
        : Ok((await projectService.GetMemberAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()),
        "Failed to get member", [.. Nf("Project not found"), (ProjectError.MemberNotFound, 404, "Member not found")]);

    /// <summary>API: đổi vai trò thành viên project.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/members/{pk}/")]
    public Task<IResult> UpdateMember(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Guid.TryParse(pk, out var mid))
            {
                return Err(400, "Invalid member id");
            }
            short? role = null;
            try
            {
                role = (await Body.ReadAsync(HttpContext))?.Short("role");
            }
            catch (BadBody) { }
            if (role is null)
            {
                return Results.Json(new { error = "Invalid request", detail = "role required" }, statusCode: 400);
            }
            return Ok((await projectService.UpdateMemberRoleAsync(slug, pid, mid, HttpContext.Me().Id, role.Value, HttpContext.RequestAborted)).ToJson());
        }, "Failed to update member", [.. Nf("Project not found"), (ProjectError.MemberNotFound, 404, "Member not found"), (ProjectError.InvalidRole, 400, "Invalid role")]);

    /// <summary>API: gỡ thành viên khỏi project.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/members/{pk}/")]
    public Task<IResult> DeleteMember(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            if (!Guid.TryParse(pk, out var mid))
            {
                return Err(400, "Invalid member id");
            }
            await projectService.DeleteMemberAsync(slug, pid, mid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove member", [.. Nf("Project not found"), (ProjectError.MemberNotFound, 404, "Member not found")]);
}
