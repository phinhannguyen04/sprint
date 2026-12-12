using Devlane.Domain.ViewsPages;

namespace Devlane.Application.ViewsPages;

/// <summary>Persistence contract implemented by <c>ViewsPagesStore</c> in Devlane.Infrastructure.</summary>
public interface IViewsPagesStore
{
    /// <summary>Thêm một view mới.</summary>
    Task InsertViewAsync(IssueView v, CancellationToken ct = default);

    /// <summary>Lấy view theo id.</summary>
    Task<IssueView?> GetViewAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê view của workspace hoặc project.</summary>
    Task<IReadOnlyList<IssueView>> ListViewsAsync(Guid workspaceId, Guid? projectId, CancellationToken ct = default);

    /// <summary>Liệt kê các view được người dùng yêu thích.</summary>
    Task<IReadOnlyList<IssueView>> ListFavoritedViewsAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của view.</summary>
    Task UpdateViewAsync(IssueView v, CancellationToken ct = default);

    /// <summary>Xoá mềm một view.</summary>
    Task DeleteViewAsync(Guid id, CancellationToken ct = default);

    /// <summary>Inserts the page and its project link(s) atomically (CreateWithProjectLink / DuplicateInTransaction).</summary>
    Task CreatePageAsync(Page p, IEnumerable<Guid> projectIds, Guid? createdBy, CancellationToken ct = default);

    /// <summary>Lấy trang theo id.</summary>
    Task<Page?> GetPageAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê các trang của workspace theo bộ lọc.</summary>
    Task<IReadOnlyList<Page>> ListPagesByWorkspaceAsync(Guid workspaceId, ListPagesOpts o, CancellationToken ct = default);

    /// <summary>Liệt kê các trang của project theo bộ lọc.</summary>
    Task<IReadOnlyList<Page>> ListPagesByProjectAsync(Guid projectId, ListPagesOpts o, CancellationToken ct = default);

    /// <summary>Liệt kê các trang con của một trang.</summary>
    Task<IReadOnlyList<Page>> ListChildrenAsync(Guid parentId, CancellationToken ct = default);

    /// <summary>Liệt kê id các project chứa trang.</summary>
    Task<IReadOnlyList<Guid>> ListProjectIdsForPageAsync(Guid pageId, CancellationToken ct = default);

    /// <summary>Lưu thông tin mô tả của trang (tên, quyền truy cập, trang cha, biểu tượng).</summary>
    Task UpdatePageMetaAsync(Page p, CancellationToken ct = default);

    /// <summary>Lưu nội dung HTML của trang.</summary>
    Task UpdatePageContentAsync(Guid id, string html, Guid updatedBy, CancellationToken ct = default);

    /// <summary>Khoá hoặc mở khoá trang.</summary>
    Task SetLockedAsync(Guid id, bool locked, CancellationToken ct = default);

    /// <summary>Bỏ lưu trữ một trang.</summary>
    Task UnarchivePageAsync(Guid id, CancellationToken ct = default);

    /// <summary>Archives the page and every descendant (not-yet-archived) in one transaction.</summary>
    Task ArchiveTreeAsync(Guid rootId, CancellationToken ct = default);

    /// <summary>Xoá mềm một trang.</summary>
    Task DeletePageAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lấy một trang cùng toàn bộ trang con cháu.</summary>
    Task<IReadOnlyList<Page>> SubtreePagesAsync(Guid rootId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Returns false when the subtree no longer matches the vetted ids (ErrSubtreeChanged).</summary>
    Task<bool> MoveTreeToProjectAsync(Guid rootId, IReadOnlyList<Guid> ids, Guid targetProjectId, Guid workspaceId, Guid userId, CancellationToken ct = default);

    /// <summary>Lưu một phiên bản nội dung của trang.</summary>
    Task CreateVersionAsync(PageVersion v, CancellationToken ct = default);

    /// <summary>Liệt kê các phiên bản của trang, mới nhất trước.</summary>
    Task<IReadOnlyList<PageVersion>> ListVersionsAsync(Guid pageId, CancellationToken ct = default);

    /// <summary>Lấy một phiên bản trang theo id.</summary>
    Task<PageVersion?> GetVersionAsync(Guid id, CancellationToken ct = default);

    /// <summary>Thêm một ghi chú dán (sticky).</summary>
    Task InsertStickyAsync(Sticky s, CancellationToken ct = default);

    /// <summary>Lấy sticky theo id.</summary>
    Task<Sticky?> GetStickyAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê sticky của người dùng trong workspace.</summary>
    Task<IReadOnlyList<Sticky>> ListStickiesAsync(Guid workspaceId, Guid ownerId, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của sticky.</summary>
    Task UpdateStickyAsync(Sticky s, CancellationToken ct = default);

    /// <summary>Xoá mềm một sticky.</summary>
    Task DeleteStickyAsync(Guid id, CancellationToken ct = default);

    /// <summary>Thêm một liên kết nhanh của người dùng.</summary>
    Task InsertLinkAsync(WorkspaceUserLink l, CancellationToken ct = default);

    /// <summary>Lấy liên kết nhanh theo id.</summary>
    Task<WorkspaceUserLink?> GetLinkAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê liên kết nhanh của người dùng trong workspace.</summary>
    Task<IReadOnlyList<WorkspaceUserLink>> ListLinksAsync(Guid workspaceId, Guid ownerId, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của liên kết nhanh.</summary>
    Task UpdateLinkAsync(WorkspaceUserLink l, CancellationToken ct = default);

    /// <summary>Xoá mềm một liên kết nhanh.</summary>
    Task DeleteLinkAsync(Guid id, CancellationToken ct = default);
}
