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
public sealed class ProjectInvitationsController(
    ProjectService projectService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê lời mời của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/invitations/")]
    [ProjectErrors("Failed to list invitations", NotFound = "Project not found")]
    public async Task<IResult> ListInvitations([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        List(await projectService.ListInvitesAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted), i => i.ToResponse());

    /// <summary>API: tạo lời mời vào project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/invitations/")]
    [ProjectErrors("Failed to create invite", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.InvalidRole, 400, "Invalid role")]
    public async Task<IResult> CreateInvitation([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateProjectInvitationRequest? b)
    {
        if (string.IsNullOrEmpty(b?.Email))
        {
            return Results.Json(new { error = "Invalid request", detail = "email is required" }, statusCode: 400);
        }
        var role = b.Role is null or 0 ? (short)10 : b.Role.Value;
        var inv = await projectService.CreateInviteAsync(slug, projectId, HttpContext.Me().Id, b.Email, role, HttpContext.RequestAborted);
        return Results.Json(inv.ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một lời mời.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/invitations/{pk}/")]
    [ProjectErrors("Failed to get invite", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.InviteNotFound, 404, "Invite not found")]
    public async Task<IResult> GetInvitation(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid invite id")] Guid pk
    ) =>
        Results.Ok((await projectService.GetInviteAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: thu hồi lời mời.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/invitations/{pk}/")]
    [ProjectErrors("Failed to delete invite", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.InviteNotFound, 404, "Invite not found")]
    public async Task<IResult> DeleteInvitation(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid invite id")] Guid pk
    )
    {
        await projectService.DeleteInviteAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: chấp nhận lời mời.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/invitations/{pk}/join/")]
    [ProjectErrors("Failed to join project", NotFound = "Project not found")]
    [ErrorResponse(ProjectError.InviteNotFound, 404, "Invite not found or already accepted")]
    public async Task<IResult> AcceptInvitation(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid invite id")] Guid pk
    ) =>
        Results.Ok((await projectService.JoinByInviteIdAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: tham gia project bằng token.</summary>
    [HttpPost("api/workspaces/{slug}/projects/join/")]
    [ProjectErrors("Failed to join project")]
    [ErrorResponse(ProjectError.InviteNotFound, 404, "Invite not found or already accepted")]
    public async Task<IResult> JoinProjects([JsonBody] JoinProjectRequest? b)
    {
        if (string.IsNullOrEmpty(b?.Token))
        {
            return Results.Json(new { error = "Invalid request", detail = "token is required" }, statusCode: 400);
        }
        return Results.Ok((await projectService.JoinByTokenAsync(b.Token, HttpContext.Me().Id, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: liệt kê lời mời của người dùng hiện tại.</summary>
    [HttpGet("api/users/me/workspaces/{slug}/projects/invitations/")]
    [ProjectErrors("Failed to list invitations", NotFound = "Workspace not found")]
    public async Task<IResult> ListMyInvitations([FromRoute] string slug) =>
        List(await projectService.ListUserInvitationsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), i => i.ToResponse());
}
