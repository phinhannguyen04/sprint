namespace Devlane.Application.Common.Interfaces;

/// <summary>
/// Tuỳ chọn: tính năng tệp đính kèm đăng ký một bản để GET /api/files/attachments/... kiểm tra quyền người gọi.
/// Trả false khi không tìm thấy hoặc không có quyền (404). Không đăng ký thì các đường dẫn đính kèm trả 503.
/// </summary>
public interface IAttachmentDownloadAuthorizer
{
    /// <summary>Kiểm tra người dùng có được tải file đính kèm của issue hay không.</summary>
    Task<bool> AuthorizeDownloadAsync(Guid issueId, Guid assetId, Guid userId, CancellationToken ct);
}
