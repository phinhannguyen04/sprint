using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>AttachmentStore</c> in Devlane.Infrastructure.</summary>
public interface IAttachmentStore
{
    /// <summary>Tạo bản ghi file và đính kèm trong một transaction.</summary>
    Task CreateAssetAndAttachmentAsync(FileAsset a, string attributesJson, IssueAttachment att, CancellationToken ct = default);

    /// <summary>Lấy bản ghi file theo id.</summary>
    Task<FileAsset?> GetAssetAsync(Guid id, CancellationToken ct = default);

    /// <summary>Đánh dấu file đã tải lên xong.</summary>
    Task MarkUploadedAsync(Guid assetId, string objectPath, CancellationToken ct = default);

    /// <summary>Liệt kê đính kèm của issue cùng bản ghi file.</summary>
    Task<(List<IssueAttachment> Attachments, List<FileAsset> Assets)> ListWithAssetsAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Lấy đính kèm theo file và issue.</summary>
    Task<IssueAttachment?> GetByAssetAsync(Guid assetId, Guid issueId, CancellationToken ct = default);

    /// <summary>Xoá mềm đính kèm và bản ghi file.</summary>
    Task SoftDeleteAsync(Guid assetId, Guid issueId, CancellationToken ct = default);
}
