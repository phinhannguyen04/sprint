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
public sealed class StatesController(
    StateService stateService
) : ProjectsControllerBase
{
    /// <summary>API: liệt kê trạng thái.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/states/")]
    [ProjectErrors("Failed to list states", NotFound = "Not found")]
    public async Task<IResult> ListStates([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId) =>
        List(await stateService.ListAsync(slug, projectId, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToResponse());

    /// <summary>API: tạo trạng thái.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/states/")]
    [ProjectErrors("Failed to create state", NotFound = "Not found")]
    public async Task<IResult> CreateState([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] CreateStateRequest? b)
    {
        if (string.IsNullOrEmpty(b?.Name))
        {
            return Results.Json(new { error = "Invalid request", detail = "name is required" }, statusCode: 400);
        }
        var st = await stateService.CreateAsync(slug, projectId, HttpContext.Me().Id, b.Name, b.Color ?? "", b.Group ?? "", HttpContext.RequestAborted);
        return Results.Json(st.ToResponse(), statusCode: 201);
    }

    /// <summary>API: sắp xếp lại trạng thái.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/states/reorder/")]
    [ProjectErrors("Failed to reorder states", NotFound = "Not found")]
    public async Task<IResult> Reorder([FromRoute] string slug, [RouteGuid("Invalid project ID")] Guid projectId, [JsonBody] ReorderStatesRequest? b)
    {
        if (b is null)
        {
            return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
        }
        var items = new List<StateSequence>();
        foreach (var state in b.States ?? [])
        {
            if (!Guid.TryParse(state?.Id, out var sid))
            {
                return Err(400, "Invalid state ID");
            }
            items.Add(new StateSequence(sid, state.Sequence ?? 0));
        }
        await stateService.ReorderAsync(slug, projectId, HttpContext.Me().Id, items, HttpContext.RequestAborted);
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
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid state ID")] Guid pk,
        [JsonBody] UpdateStateRequest? b
    )
    {
        var name = string.IsNullOrEmpty(b?.Name) ? null : b.Name;
        var color = string.IsNullOrEmpty(b?.Color) ? null : b.Color;
        var st = await stateService.UpdateAsync(slug, projectId, pk, HttpContext.Me().Id, name, color, b?.Group, b?.Sequence, b?.Default, HttpContext.RequestAborted);
        return Results.Ok(st.ToResponse());
    }

    /// <summary>API: xoá trạng thái.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/states/{pk}/")]
    [ProjectErrors("Failed to delete state")]
    [ErrorResponse(ProjectError.StateNotFound, 404, "State not found")]
    [ErrorResponse(ProjectError.Forbidden, 404, "State not found")]
    public async Task<IResult> DeleteState(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid state ID")] Guid pk
    )
    {
        await stateService.DeleteAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
