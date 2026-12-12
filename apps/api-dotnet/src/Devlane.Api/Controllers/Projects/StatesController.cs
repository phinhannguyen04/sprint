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
    public Task<IResult> ListStates([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
        !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
        : List(await stateService.ListAsync(slug, pid, HttpContext.Me().Id, HttpContext.RequestAborted), x => x.ToJson()),
        "Failed to list states", Nf("Not found"));

    /// <summary>API: tạo trạng thái.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/states/")]
    public Task<IResult> CreateState([FromRoute] string slug, [FromRoute] string projectId) =>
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
            var st = await stateService.CreateAsync(slug, pid, HttpContext.Me().Id, name, b.Str("color") ?? "", b.Str("group") ?? "", HttpContext.RequestAborted);
            return Results.Json(st.ToJson(), statusCode: 201);
        }, "Failed to create state", Nf("Not found"));

    /// <summary>API: sắp xếp lại trạng thái.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/states/reorder/")]
    public Task<IResult> Reorder([FromRoute] string slug, [FromRoute] string projectId) =>
        Run(async () =>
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
        }, "Failed to reorder states", Nf("Not found"));

    /// <summary>API: cập nhật trạng thái.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/states/{pk}/")]
    public Task<IResult> UpdateState(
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
    }, "Failed to update state", [(ProjectError.StateNotFound, 404, "State not found"), (ProjectError.Forbidden, 404, "State not found"),
        (ProjectError.InvalidStateGroup, 400, "Invalid state group")]);

    /// <summary>API: xoá trạng thái.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/states/{pk}/")]
    public Task<IResult> DeleteState(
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
            if (!Guid.TryParse(pk, out var sid))
            {
                return Err(400, "Invalid state ID");
            }
            await stateService.DeleteAsync(slug, pid, sid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete state", (ProjectError.StateNotFound, 404, "State not found"), (ProjectError.Forbidden, 404, "State not found"));
}
