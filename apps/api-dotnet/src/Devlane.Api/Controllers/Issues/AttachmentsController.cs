using System.Globalization;
using Devlane.Api.Binding;
using Devlane.Api.Common;
using Devlane.Api.Contracts.Issues;
using Devlane.Api.Errors;
using Devlane.Application.Issues;
using Devlane.Domain.Issues;
using Devlane.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Devlane.Api.Controllers.Issues;

[ApiController]
[Authorize]
public sealed class AttachmentsController(
    AttachmentService attachmentService
) : IssuesControllerBase
{
    /// <summary>API: liệt kê file đính kèm.</summary>
    [HttpGet("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/")]
    [HttpGet("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/")]
    [IssueErrors("Failed to list attachments")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    public async Task<IResult> ListAttachments(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid issueId
    )
    {
        return Results.Ok(await attachmentService.ListAsync(slug, projectId, issueId, HttpContext.Me().Id, HttpContext.RequestAborted));
    }

    /// <summary>API: khởi tạo tải file đính kèm.</summary>
    [HttpPost("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/")]
    [HttpPost("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/")]
    [IssueErrors("Failed to initiate upload")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.StorageNotConfigured, 503, "File storage is not configured")]
    public async Task<IResult> CreateAttachment(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid issueId,
        [JsonBody] CreateAttachmentRequest? b
    )
    {
        if (b is null)
        {
            return Detail("Invalid request", "invalid JSON");
        }
        if (string.IsNullOrEmpty(b.Name))
        {
            return Detail("Invalid request", IssueRequestRules.RequiredDetail("name"));
        }
        return Results.Json(await attachmentService.InitiateUploadAsync(slug, projectId, issueId, HttpContext.Me().Id, b.Name, b.Size ?? 0, b.Type ?? "", HttpContext.RequestAborted), statusCode: 201);
    }

    /// <summary>API: xác nhận file đã tải lên.</summary>
    [HttpPatch("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/{assetId}/")]
    [HttpPatch("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/{assetId}/")]
    [IssueErrors("Failed to confirm upload")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.AttachmentNotFound, 404, "Not found")]
    public async Task<IResult> UpdateAttachment(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid issueId,
        [RouteGuid("Invalid asset ID")] Guid assetId
    )
    {
        await attachmentService.ConfirmUploadAsync(slug, projectId, issueId, assetId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>API: xoá file đính kèm.</summary>
    [HttpDelete("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/{assetId}/")]
    [HttpDelete("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/{assetId}/")]
    [IssueErrors("Failed to delete attachment")]
    [ErrorResponse(IssueError.Denied, 404, "Not found")]
    [ErrorResponse(IssueError.AttachmentNotFound, 404, "Not found")]
    public async Task<IResult> DeleteAttachment(
        [FromRoute] string slug,
        [RouteGuid("Invalid project ID")] Guid projectId,
        [RouteGuid("Invalid issue ID")] Guid issueId,
        [RouteGuid("Invalid asset ID")] Guid assetId
    )
    {
        await attachmentService.DeleteAsync(slug, projectId, issueId, assetId, HttpContext.Me().Id, HttpContext.RequestAborted);
        return Results.NoContent();
    }
}
