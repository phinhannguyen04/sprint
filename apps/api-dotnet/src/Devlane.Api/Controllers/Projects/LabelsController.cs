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
public sealed class LabelsController(
    LabelService labelService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê nhãn của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issue-labels/")]
    [ProjectErrors("Failed to list labels", NotFound = "Not found")]
    public async Task<IResult> ListIssueLabels([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        List(await labelService.ListByProjectAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted), l => l.ToResponse());

    /// <summary>API: tạo nhãn.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issue-labels/")]
    [ProjectErrors("Failed to create label", NotFound = "Not found")]
    public async Task<IResult> CreateIssueLabel([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateLabelRequest? b)
    {
        if (string.IsNullOrEmpty(b?.Name))
        {
            return Results.Json(new { error = "Invalid request", detail = "name is required" }, statusCode: 400);
        }
        var l = await labelService.CreateAsync(slug, projectId, HttpContext.Me().Id, b.Name, b.Color ?? "", HttpContext.RequestAborted);
        return Results.Json(l.ToResponse(), statusCode: 201);
    }

    /// <summary>API: cập nhật nhãn.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issue-labels/{pk}/")]
    [ProjectErrors("Failed to update label")]
    [ErrorResponse(ProjectError.LabelNotFound, 404, "Label not found")]
    [ErrorResponse(ProjectError.Forbidden, 404, "Label not found")]
    public async Task<IResult> UpdateIssueLabel(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid label ID")] Guid pk,
        [JsonBody] UpdateLabelRequest? b
    )
    {
        var name = string.IsNullOrEmpty(b?.Name) ? null : b.Name;
        var color = string.IsNullOrEmpty(b?.Color) ? null : b.Color;
        return Results.Ok((await labelService.UpdateAsync(slug, projectId, pk, HttpContext.Me().Id, name, color, HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá nhãn.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issue-labels/{pk}/")]
    [ProjectErrors("Failed to delete label")]
    [ErrorResponse(ProjectError.LabelNotFound, 404, "Label not found")]
    [ErrorResponse(ProjectError.Forbidden, 404, "Label not found")]
    public async Task<IResult> DeleteIssueLabel(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid label ID")] Guid pk
    )
    {
        await labelService.DeleteAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
