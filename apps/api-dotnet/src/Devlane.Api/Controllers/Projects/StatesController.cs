using Devlane.Api.Errors;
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
public sealed class StatesController(
    StateService stateService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê trạng thái.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/states/")]
    [ProjectErrors("Failed to list states", NotFound = "Not found")]
    public async Task<IResult> ListStates([FromRoute] string slug, [FromRoute] string projectId) =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : List(await stateService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToJson());

    /// <summary>API: tạo trạng thái.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/states/")]
    [ProjectErrors("Failed to create state", NotFound = "Not found")]
    public async Task<IResult> CreateState([FromRoute] string slug, [FromRoute] string projectId)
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
        var st = await stateService.CreateAsync(slug, pid, HttpContext.Me().Id, name, b.Str("color") ?? "", b.Str("group") ?? "", HttpContext.RequestAborted);
        return Results.Json(st.ToJson(), statusCode: 201);
    }

    /// <summary>API: sắp xếp lại trạng thái.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/states/reorder/")]
    [ProjectErrors("Failed to reorder states", NotFound = "Not found")]
    public async Task<IResult> Reorder([FromRoute] string slug, [FromRoute] string projectId)
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        var raw = await Body.ReadAsync(HttpContext);
        if (raw is null)
        {
            return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
        }
        var items = new List<StateSequence>();
        foreach (var (id, seq) in ReadStatesArray(raw))
        {
            if (!Guid.TryParse(id, out var sid))
            {
                return Err(400, "Invalid state ID");
            }
            items.Add(new StateSequence(sid, seq));
        }
        await stateService.ReorderAsync(slug, pid, HttpContext.Me().Id, items, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: cập nhật trạng thái.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/states/{pk}/")]
    [ProjectErrors("Failed to update state")]
    [ErrorResponse(ProjectError.StateNotFound, 404, "State not found")]
    [ErrorResponse(ProjectError.Forbidden, 404, "State not found")]
    [ErrorResponse(ProjectError.InvalidStateGroup, 400, "Invalid state group")]
    public async Task<IResult> UpdateState(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        if (!Guid.TryParse(pk, out var sid))
        {
            return Err(400, "Invalid state ID");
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
        var st = await stateService.UpdateAsync(slug, pid, sid, HttpContext.Me().Id, name, color, b?.TryStr("group"),
            b?.Try(x => x.Dbl("sequence")), b?.Try(x => x.Bool("default")), HttpContext.RequestAborted);
        return Ok(st.ToJson());
    }

    /// <summary>API: xoá trạng thái.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/states/{pk}/")]
    [ProjectErrors("Failed to delete state")]
    [ErrorResponse(ProjectError.StateNotFound, 404, "State not found")]
    [ErrorResponse(ProjectError.Forbidden, 404, "State not found")]
    public async Task<IResult> DeleteState(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    )
    {
        if (!Guid.TryParse(projectId, out var pid))
        {
            return Err(400, "Invalid project ID");
        }
        if (!Guid.TryParse(pk, out var sid))
        {
            return Err(400, "Invalid state ID");
        }
        await stateService.DeleteAsync(slug, pid, sid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
