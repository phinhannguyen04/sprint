using Devlane.Api.Errors;
using System.Globalization;
using Devlane.Api.Common;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Issues;

[ApiController]
[Authorize]
public sealed class IssueLinksController(
    IssueService issueService
) : IssuesControllerBase
{
    /// <summary>API: liệt kê liên kết của issue.</summary>
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-links/")]
    [HttpGet("api/workspaces/{slug}/projects/{projectId}/epics/{pk}/links/")]
    [IssueErrors("Failed to list links", NotFound = "Not found")]
    public async Task<IResult> ListIssueLinks(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    ) =>
        !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await issueService.ListLinksAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted), l => l.ToJson());

    /// <summary>API: thêm liên kết vào issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-links/")]
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/epics/{pk}/links/")]
    [IssueErrors("Failed to create link", NotFound = "Not found")]
    public async Task<IResult> CreateIssueLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk
    )
    {
        if (!Ids(projectId, pk, out var pid, out var iid, out var e))
        {
            return e!;
        }
        var b = await Body.ReadAsync(HttpContext);
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        var title = b.Str("title");
        var url = b.Str("url");
        if (string.IsNullOrEmpty(url))
        {
            return Detail("Invalid request", IssueBodyX.RequiredDetail("URL"));
        }
        return Results.Json((await issueService.CreateLinkAsync(slug, pid, iid, HttpContext.Me().Id, title ?? "", url, HttpContext.RequestAborted)).ToJson(), statusCode: 201);
    }

    /// <summary>API: cập nhật liên kết của issue.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-links/{linkId}/")]
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/epics/{pk}/links/{linkId}/")]
    [IssueErrors("Failed to update link", NotFound = "Not found")]
    public async Task<IResult> UpdateIssueLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk,
        [FromRoute] string linkId
    )
    {
        if (!Ids(projectId, pk, out var pid, out var iid, out var e))
        {
            return e!;
        }
        if (!Guid.TryParse(linkId, out var lid))
        {
            return Err(400, "Invalid link ID");
        }
        string? title = null, url = null;
        try
        {
            var b = await Body.ReadAsync(HttpContext);
            title = b?.Str("title");
            url = b?.Str("url");
        }
        catch (BadBody) { }
        return Ok((await issueService.UpdateLinkAsync(slug, pid, iid, lid, HttpContext.Me().Id, title ?? "", url ?? "", HttpContext.RequestAborted)).ToJson());
    }

    /// <summary>API: xoá liên kết của issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-links/{linkId}/")]
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/epics/{pk}/links/{linkId}/")]
    [IssueErrors("Failed to delete link", NotFound = "Not found")]
    public async Task<IResult> DeleteIssueLink(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string pk,
        [FromRoute] string linkId
    )
    {
        if (!Ids(projectId, pk, out var pid, out var iid, out var e))
        {
            return e!;
        }
        if (!Guid.TryParse(linkId, out var lid))
        {
            return Err(400, "Invalid link ID");
        }
        await issueService.DeleteLinkAsync(slug, pid, iid, lid, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
