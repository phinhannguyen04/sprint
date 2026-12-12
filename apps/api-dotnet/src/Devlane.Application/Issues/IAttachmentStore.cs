using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>AttachmentStore</c> in Devlane.Infrastructure.</summary>
public interface IAttachmentStore
{
    Task CreateAssetAndAttachmentAsync(FileAsset a, string attributesJson, IssueAttachment att, CancellationToken ct = default);

    Task<FileAsset?> GetAssetAsync(Guid id, CancellationToken ct = default);

    Task MarkUploadedAsync(Guid assetId, string objectPath, CancellationToken ct = default);

    Task<(List<IssueAttachment> Attachments, List<FileAsset> Assets)> ListWithAssetsAsync(Guid issueId, CancellationToken ct = default);

    Task<IssueAttachment?> GetByAssetAsync(Guid assetId, Guid issueId, CancellationToken ct = default);

    Task SoftDeleteAsync(Guid assetId, Guid issueId, CancellationToken ct = default);
}
