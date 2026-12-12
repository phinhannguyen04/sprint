using System.Text.Json.Nodes;
using Devlane.Api.Auth;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Auth;
using Devlane.Api.Contracts.Workspaces;
using Devlane.Api.Errors;
using Devlane.Application.Auth;
using Devlane.Application.Instance;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Devlane.Api.Controllers;

[ApiController]
[Authorize]
public sealed class WorkspacesController(
    WorkspaceService workspaceService,
    IInstanceSettings instanceSettings
) : CoreControllerBase
{
    /// <summary>API: liệt kê workspace của người dùng.</summary>
    [HttpGet("api/users/me/workspaces/")]
    [WorkspaceErrors("Failed to list workspaces")]
    public async Task<IResult> ListWorkspaces() =>
        Results.Ok((await workspaceService.ListForUserAsync(HttpContext.GetUser()!.Id, HttpContext.RequestAborted)).Select(w => w.ToResponse()));

    /// <summary>API: kiểm tra slug còn trống hay không.</summary>
    [HttpGet("api/workspace-slug-check/")]
    [WorkspaceErrors("Check failed")]
    public async Task<IResult> GetWorkspaceSlugCheck([FromQuery] string? slug) =>
        Results.Ok(new { status = await workspaceService.SlugAvailableAsync(slug ?? "", HttpContext.RequestAborted) });

    /// <summary>API: tạo workspace, tôn trọng cài đặt chỉ quản trị được tạo.</summary>
    [HttpPost("api/workspaces/")]
    [WorkspaceErrors("Failed to create workspace")]
    public async Task<IResult> CreateWorkspace(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateWorkspaceRequest? b
    )
    {
        if (b is null || string.IsNullOrWhiteSpace(b.Name))
        {
            return Err(400, "Invalid request");
        }
        // general.only_admin_can_create_workspace: when set and admin_email is non-empty, only that email may create.
        var general = await instanceSettings.GetAsync("general", HttpContext.RequestAborted);
        if (general?["only_admin_can_create_workspace"]?.GetValue<bool>() == true)
        {
            var adminEmail = (general["admin_email"]?.GetValue<string>() ?? "").Trim().ToLowerInvariant();
            var userEmail = (HttpContext.GetUser()!.Email ?? "").Trim().ToLowerInvariant();
            if (adminEmail != "" && userEmail != adminEmail)
            {
                return Err(403, "Only the instance admin can create workspaces");
            }
        }
        return Results.Json((await workspaceService.CreateAsync(b.Name, b.Slug, b.OrganizationSize, HttpContext.GetUser()!.Id, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: lấy một workspace.</summary>
    [HttpGet("api/workspaces/{slug}/")]
    [WorkspaceErrors("Failed to get workspace")]
    public async Task<IResult> GetWorkspace([FromRoute] string slug) =>
        Results.Ok((await workspaceService.GetBySlugAsync(slug, HttpContext.GetUser()!.Id, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: cập nhật workspace.</summary>
    [HttpPatch("api/workspaces/{slug}/")]
    [WorkspaceErrors("Failed to update workspace")]
    public async Task<IResult> UpdateWorkspace(
        [FromRoute] string slug,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] UpdateWorkspaceRequest? b
    ) =>
        Results.Ok((await workspaceService.UpdateAsync(slug, HttpContext.GetUser()!.Id,
            string.IsNullOrEmpty(b?.Name) ? null : b.Name, string.IsNullOrEmpty(b?.Slug) ? null : b.Slug, b?.Logo, HttpContext.RequestAborted)).ToResponse());

    /// <summary>API: xoá workspace.</summary>
    [HttpDelete("api/workspaces/{slug}/")]
    [WorkspaceErrors("Failed to delete workspace")]
    public async Task<IResult> DeleteWorkspace([FromRoute] string slug)
    {
        await workspaceService.DeleteAsync(slug, HttpContext.GetUser()!.Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: liệt kê thành viên workspace.</summary>
    [HttpGet("api/workspaces/{slug}/members/")]
    [WorkspaceErrors("Failed to list members")]
    public async Task<IResult> ListMembers([FromRoute] string slug) =>
        Results.Ok((await workspaceService.ListMembersAsync(slug, HttpContext.GetUser()!.Id, HttpContext.RequestAborted)).Select(m => m.ToResponse()));
}
