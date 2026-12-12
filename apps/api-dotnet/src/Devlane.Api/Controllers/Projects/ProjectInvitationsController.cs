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
public sealed class ProjectInvitationsController(
    ProjectService projectService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê lời mời của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/invitations/")]
    public Task<IResult> ListInvitations([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : List(await projectService.ListInvitesAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted), i => i.ToJson()),
        "Failed to list invitations", Nf("Project not found"));

    /// <summary>API: tạo lời mời vào project.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/invitations/")]
    public Task<IResult> CreateInvitation([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var b = await Body.ReadAsync(HttpContext);
            var email = b?.Str("email");
            if (b is null || string.IsNullOrEmpty(email))
            {
                return Results.Json(new { error = "Invalid request", detail = "Key: 'Email' Error:Field validation for 'Email' failed on the 'required' tag" }, statusCode: 400);
            }
            var role = b.Short("role") ?? 0;
            if (role == 0)
            {
                role = 10;
            }
            var inv = await projectService.CreateInviteAsync(slug, pid, HttpContext.Me().Id, email, role, HttpContext.RequestAborted);
            return Results.Json(inv.ToJson(), statusCode: 201);
        }, "Failed to create invite", [.. Nf("Project not found"), (ProjectError.InvalidRole, 400, "Invalid role")]);

    /// <summary>API: lấy một lời mời.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/invitations/{pk}/")]
    public Task<IResult> GetInvitation(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(async () =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : !Guid.TryParse(pk, out var iid) ? Err(400, "Invalid invite id")
        : Ok((await projectService.GetInviteAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()),
        "Failed to get invite", [.. Nf("Project not found"), (ProjectError.InviteNotFound, 404, "Invite not found")]);

    /// <summary>API: thu hồi lời mời.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/invitations/{pk}/")]
    public Task<IResult> DeleteInvitation(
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
            if (!Guid.TryParse(pk, out var iid))
            {
                return Err(400, "Invalid invite id");
            }
            await projectService.DeleteInviteAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete invite", [.. Nf("Project not found"), (ProjectError.InviteNotFound, 404, "Invite not found")]);

    /// <summary>API: chấp nhận lời mời.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/invitations/{pk}/join/")]
    public Task<IResult> AcceptInvitation(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        Run(async () =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : !Guid.TryParse(pk, out var iid) ? Err(400, "Invalid invite id")
        : Ok((await projectService.JoinByInviteIdAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson()),
        "Failed to join project", [.. Nf("Project not found"), (ProjectError.InviteNotFound, 404, "Invite not found or already accepted")]);

    /// <summary>API: tham gia project bằng token.</summary>
    [HttpPost("api/workspaces/{slug}/projects/join/")]
    public Task<IResult> JoinProjects() =>
        Run(async () =>
        {
            var token = (await Body.ReadAsync(HttpContext))?.TryStr("token");
            if (string.IsNullOrEmpty(token))
            {
                return Results.Json(new { error = "Invalid request", detail = "Key: 'Token' Error:Field validation for 'Token' failed on the 'required' tag" }, statusCode: 400);
            }
            return Ok((await projectService.JoinByTokenAsync(token, HttpContext.Me().Id, HttpContext.RequestAborted)).ToJson());
        }, "Failed to join project", (ProjectError.InviteNotFound, 404, "Invite not found or already accepted"));

    /// <summary>API: liệt kê lời mời của người dùng hiện tại.</summary>
    [HttpGet("api/users/me/workspaces/{slug}/projects/invitations/")]
    public Task<IResult> ListMyInvitations([FromRoute] string slug) =>
        Run(async () =>
        List(await projectService.ListUserInvitationsAsync(slug, HttpContext.Me().Id, HttpContext.RequestAborted), i => i.ToJson()),
        "Failed to list invitations", Nf("Workspace not found"));
}
