namespace Devlane.Application.Common.Interfaces;

/// <summary>
/// Optional: the Attachments feature registers one of these so GET /api/files/attachments/... can authorize the caller
/// (Go AttachmentService.AuthorizeDownload). Return false for "not found or forbidden" (-> 404). If none is registered,
/// attachment paths answer 503 exactly like Go with a nil service.
/// </summary>
public interface IAttachmentDownloadAuthorizer
{
    /// <summary>Kiểm tra người dùng có được tải file đính kèm của issue hay không.</summary>
    Task<bool> AuthorizeDownloadAsync(Guid issueId, Guid assetId, Guid userId, CancellationToken ct);
}
