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
public sealed class AttachmentsController(
    AttachmentService attachmentService
) : IssuesControllerBase
{
    /// <summary>API: liệt kê file đính kèm.</summary>
    [HttpGet("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/")]
    [HttpGet("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/")]
    public Task<IResult> ListAttachments(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string issueId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, issueId, out var pid, out var iid, out var e))
            {
                return e!;
            }
            return Results.Ok(await attachmentService.ListAsync(slug, pid, iid, HttpContext.Me().Id, HttpContext.RequestAborted));
        }, "Failed to list attachments", (IssueError.Denied, 404, "Not found"));

    /// <summary>API: khởi tạo tải file đính kèm.</summary>
    [HttpPost("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/")]
    [HttpPost("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/")]
    public Task<IResult> CreateAttachment(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string issueId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, issueId, out var pid, out var iid, out var e))
            {
                return e!;
            }
            var b = await Body.ReadAsync(HttpContext);
            if (b is null)
            {
                return Detail("Invalid request", "invalid JSON");
            }
            var name = b.Str("name");
            var size = b.Dbl("size") ?? 0;
            var type = b.Str("type");
            if (string.IsNullOrEmpty(name))
            {
                return Detail("Invalid request", IssueBodyX.RequiredDetail("Name"));
            }
            return Results.Json(await attachmentService.InitiateUploadAsync(slug, pid, iid, HttpContext.Me().Id, name, size, type ?? "", HttpContext.RequestAborted), statusCode: 201);
        }, "Failed to initiate upload", (IssueError.Denied, 404, "Not found"), (IssueError.StorageNotConfigured, 503, "File storage is not configured"));

    /// <summary>API: xác nhận file đã tải lên.</summary>
    [HttpPatch("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/{assetId}/")]
    [HttpPatch("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/{assetId}/")]
    public Task<IResult> UpdateAttachment(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string issueId,
        [FromRoute] string assetId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, issueId, out var pid, out var iid, out var e))
            {
                return e!;
            }
            if (!Guid.TryParse(assetId, out var aid))
            {
                return Err(400, "Invalid asset ID");
            }
            await attachmentService.ConfirmUploadAsync(slug, pid, iid, aid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to confirm upload", (IssueError.Denied, 404, "Not found"), (IssueError.AttachmentNotFound, 404, "Not found"));

    /// <summary>API: xoá file đính kèm.</summary>
    [HttpDelete("api/assets/v2/workspaces/{slug}/projects/{projectId}/issues/{issueId}/attachments/{assetId}/")]
    [HttpDelete("api/assets/v2/workspaces/{slug}/projects/{projectId}/epics/{issueId}/attachments/{assetId}/")]
    public Task<IResult> DeleteAttachment(
        [FromRoute] string slug,
        [FromRoute] string projectId,
        [FromRoute] string issueId,
        [FromRoute] string assetId
    ) =>
        Run(HttpContext, async () =>
        {
            if (!Ids(projectId, issueId, out var pid, out var iid, out var e))
            {
                return e!;
            }
            if (!Guid.TryParse(assetId, out var aid))
            {
                return Err(400, "Invalid asset ID");
            }
            await attachmentService.DeleteAsync(slug, pid, iid, aid, HttpContext.Me().Id, HttpContext.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete attachment", (IssueError.Denied, 404, "Not found"), (IssueError.AttachmentNotFound, 404, "Not found"));
}
