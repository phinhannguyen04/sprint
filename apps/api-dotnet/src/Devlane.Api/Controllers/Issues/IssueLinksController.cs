using System.Globalization;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Issues;
using Devlane.Api.Errors;
using Devlane.Application.Issues;
using Devlane.Application.Users;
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
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk
    ) =>
        JsonList(await issueService.ListLinksAsync(slug, projectId, pk, HttpContext.Me().Id, HttpContext.RequestAborted), l => l.ToResponse());

    /// <summary>API: thêm liên kết vào issue.</summary>
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-links/")]
    [HttpPost("api/workspaces/{slug}/projects/{projectId}/epics/{pk}/links/")]
    [IssueErrors("Failed to create link", NotFound = "Not found")]
    public async Task<IResult> CreateIssueLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [JsonBody] CreateIssueLinkRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.Url))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("url"));
        }
        return Results.Json((await issueService.CreateLinkAsync(slug, projectId, pk, HttpContext.Me().Id, b.Title ?? "", b.Url, HttpContext.RequestAborted)).ToResponse(), statusCode: 201);
    }

    /// <summary>API: cập nhật liên kết của issue.</summary>
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-links/{linkId}/")]
    [HttpPatch("api/workspaces/{slug}/projects/{projectId}/epics/{pk}/links/{linkId}/")]
    [IssueErrors("Failed to update link", NotFound = "Not found")]
    public async Task<IResult> UpdateIssueLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [RouteGuid("Invalid link ID")] Guid linkId,
        [JsonBody] UpdateIssueLinkRequest? b
    )
    {
        return Results.Ok((await issueService.UpdateLinkAsync(slug, projectId, pk, linkId, HttpContext.Me().Id, b?.Title ?? "", b?.Url ?? "", HttpContext.RequestAborted)).ToResponse());
    }

    /// <summary>API: xoá liên kết của issue.</summary>
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/issues/{pk}/issue-links/{linkId}/")]
    [HttpDelete("api/workspaces/{slug}/projects/{projectId}/epics/{pk}/links/{linkId}/")]
    [IssueErrors("Failed to delete link", NotFound = "Not found")]
    public async Task<IResult> DeleteIssueLink(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid pk,
        [RouteGuid("Invalid link ID")] Guid linkId
    )
    {
        await issueService.DeleteLinkAsync(slug, projectId, pk, linkId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
