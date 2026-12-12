using Devlane.Domain.ViewsPages;

namespace Devlane.Application.ViewsPages;

/// <summary>Persistence contract implemented by <c>ViewsPagesStore</c> in Devlane.Infrastructure.</summary>
public interface IViewsPagesStore
{
    Task InsertViewAsync(IssueView v, CancellationToken ct = default);

    Task<IssueView?> GetViewAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<IssueView>> ListViewsAsync(Guid workspaceId, Guid? projectId, CancellationToken ct = default);

    Task<IReadOnlyList<IssueView>> ListFavoritedViewsAsync(Guid workspaceId, Guid userId, CancellationToken ct = default);

    Task UpdateViewAsync(IssueView v, CancellationToken ct = default);

    Task DeleteViewAsync(Guid id, CancellationToken ct = default);

    /// <summary>Inserts the page and its project link(s) atomically (CreateWithProjectLink / DuplicateInTransaction).</summary>
    Task CreatePageAsync(Page p, IEnumerable<Guid> projectIds, Guid? createdBy, CancellationToken ct = default);

    Task<Page?> GetPageAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Page>> ListPagesByWorkspaceAsync(Guid workspaceId, ListPagesOpts o, CancellationToken ct = default);

    Task<IReadOnlyList<Page>> ListPagesByProjectAsync(Guid projectId, ListPagesOpts o, CancellationToken ct = default);

    Task<IReadOnlyList<Page>> ListChildrenAsync(Guid parentId, CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListProjectIdsForPageAsync(Guid pageId, CancellationToken ct = default);

    Task UpdatePageMetaAsync(Page p, CancellationToken ct = default);

    Task UpdatePageContentAsync(Guid id, string html, Guid updatedBy, CancellationToken ct = default);

    Task SetLockedAsync(Guid id, bool locked, CancellationToken ct = default);

    Task UnarchivePageAsync(Guid id, CancellationToken ct = default);

    /// <summary>Archives the page and every descendant (not-yet-archived) in one transaction.</summary>
    Task ArchiveTreeAsync(Guid rootId, CancellationToken ct = default);

    Task DeletePageAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Page>> SubtreePagesAsync(Guid rootId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Returns false when the subtree no longer matches the vetted ids (ErrSubtreeChanged).</summary>
    Task<bool> MoveTreeToProjectAsync(Guid rootId, IReadOnlyList<Guid> ids, Guid targetProjectId, Guid workspaceId, Guid userId, CancellationToken ct = default);

    Task CreateVersionAsync(PageVersion v, CancellationToken ct = default);

    Task<IReadOnlyList<PageVersion>> ListVersionsAsync(Guid pageId, CancellationToken ct = default);

    Task<PageVersion?> GetVersionAsync(Guid id, CancellationToken ct = default);

    Task InsertStickyAsync(Sticky s, CancellationToken ct = default);

    Task<Sticky?> GetStickyAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Sticky>> ListStickiesAsync(Guid workspaceId, Guid ownerId, CancellationToken ct = default);

    Task UpdateStickyAsync(Sticky s, CancellationToken ct = default);

    Task DeleteStickyAsync(Guid id, CancellationToken ct = default);

    Task InsertLinkAsync(WorkspaceUserLink l, CancellationToken ct = default);

    Task<WorkspaceUserLink?> GetLinkAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<WorkspaceUserLink>> ListLinksAsync(Guid workspaceId, Guid ownerId, CancellationToken ct = default);

    Task UpdateLinkAsync(WorkspaceUserLink l, CancellationToken ct = default);

    Task DeleteLinkAsync(Guid id, CancellationToken ct = default);
}
