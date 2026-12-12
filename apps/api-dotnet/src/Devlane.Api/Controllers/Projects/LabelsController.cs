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
public sealed class LabelsController(
    LabelService labelService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê nhãn của project.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issue-labels/")]
    public Task<IResult> ListIssueLabels([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : List(await labelService.ListByProjectAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted), l => l.ToJson()),
        "Failed to list labels", Nf("Not found"));

    /// <summary>API: tạo nhãn.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issue-labels/")]
    public Task<IResult> CreateIssueLabel([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid))
            {
                return Err(400, "Invalid project ID");
            }
            var b = await Body.ReadAsync(HttpContext);
            var name = b?.Str("name");
            if (b is null || string.IsNullOrEmpty(name))
            {
                return Results.Json(new { error = "Invalid request", detail = "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag" }, statusCode: 400);
            }
            var l = await labelService.CreateAsync(slug, pid, HttpContext.Me().Id, name, b.Str("color") ?? "", HttpContext.RequestAborted);
            return Results.Json(l.ToJson(), statusCode: 201);
        }, "Failed to create label", Nf("Not found"));

    /// <summary>API: cập nhật nhãn.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issue-labels/{pk}/")]
    public Task<IResult> UpdateIssueLabel(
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
            if (!Guid.TryParse(pk, out var lid))
            {
                return Err(400, "Invalid label ID");
            }
            var b = await Body.ReadAsync(HttpContext);
            var name = b?.TryStr("name");
            if (name == "")
            {
                name = null;
            }
            var color = b?.TryStr("color");
            if (color == "")
            {
                color = null;
            }
            return Ok((await labelService.UpdateAsync(slug, pid, lid, HttpContext.Me().Id, name, color, HttpContext.RequestAborted)).ToJson());
        }, "Failed to update label", (ProjectError.LabelNotFound, 404, "Label not found"), (ProjectError.Forbidden, 404, "Label not found"));

    /// <summary>API: xoá nhãn.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issue-labels/{pk}/")]
    public Task<IResult> DeleteIssueLabel(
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
            if (!Guid.TryParse(pk, out var lid))
            {
                return Err(400, "Invalid label ID");
            }
            await labelService.DeleteAsync(slug, pid, lid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete label", (ProjectError.LabelNotFound, 404, "Label not found"), (ProjectError.Forbidden, 404, "Label not found"));
}
