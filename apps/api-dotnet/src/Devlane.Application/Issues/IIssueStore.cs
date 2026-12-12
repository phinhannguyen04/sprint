using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Persistence contract implemented by <c>IssueStore</c> in Devlane.Infrastructure.</summary>
public interface IIssueStore
{
    /// <summary>Lấy issue theo id, bỏ qua bản ghi đã xoá.</summary>
    Task<Issue?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Resolves a per-project sequence number to an issue ("DEV-42" -> issue).</summary>
    Task<Issue?> GetByProjectAndSequenceAsync(Guid projectId, int sequenceId, CancellationToken ct = default);

    /// <summary>Lấy nhiều issue theo danh sách id, truy vấn theo từng lô.</summary>
    Task<IReadOnlyList<Issue>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default);

    /// <summary>Liệt kê issue đang hoạt động của project, có phân trang.</summary>
    Task<List<Issue>> ListByProjectAsync(Guid projectId, int limit, int offset, CancellationToken ct = default);

    /// <summary>Liệt kê issue đã lưu trữ của project.</summary>
    Task<List<Issue>> ListArchivedByProjectAsync(Guid projectId, int limit, int offset, CancellationToken ct = default);

    /// <summary>Liệt kê issue đã lưu trữ của workspace.</summary>
    Task<List<Issue>> ListArchivedByWorkspaceAsync(Guid workspaceId, int limit, int offset, CancellationToken ct = default);

    /// <summary>Liệt kê issue nháp của workspace.</summary>
    Task<List<Issue>> ListDraftsByWorkspaceAsync(Guid workspaceId, int limit, int offset, CancellationToken ct = default);

    /// <summary>Liệt kê epic của project.</summary>
    Task<List<Issue>> ListEpicsByProjectAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Liệt kê các issue thuộc một epic.</summary>
    Task<List<Issue>> ListIssuesByEpicAsync(Guid epicId, CancellationToken ct = default);

    /// <summary>For every epic in the project: child (non-epic) issue counts by state group, keyed by epic id.</summary>
    Task<Dictionary<Guid, Dictionary<string, int>>> EpicStateDistributionBulkAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Liệt kê id người nhận của issue.</summary>
    Task<List<Guid>> ListAssigneesForIssueAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Liệt kê id nhãn của issue.</summary>
    Task<List<Guid>> ListLabelsForIssueAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Fills AssigneeIds/LabelIds/CycleIds/ModuleIds for the given issues (cycle/module tables are optional).</summary>
    Task HydrateAsync(IReadOnlyCollection<Issue> issues, CancellationToken ct = default);

    /// <summary>Inserts the issue and allocates the next per-project sequence_id (serialized per project via a row lock).</summary>
    Task CreateAsync(Issue i, CancellationToken ct = default);

    /// <summary>Writes only the given columns (plus updated_at). Returns rows affected among live (not deleted) issues.</summary>
    Task<int> UpdateFieldsAsync(Guid issueId, Dictionary<string, object?> fields, CancellationToken ct = default);

    /// <summary>Updates the given columns for many issues scoped to a project. Returns rows affected.</summary>
    Task<int> BulkUpdateFieldsAsync(Guid projectId, IReadOnlyList<Guid> ids, Dictionary<string, object?> updates, CancellationToken ct = default);

    /// <summary>Lưu trữ hoặc bỏ lưu trữ một issue.</summary>
    Task<int> SetArchivedAsync(Guid id, bool archived, CancellationToken ct = default);

    /// <summary>Lưu trữ hoặc bỏ lưu trữ nhiều issue của project.</summary>
    Task<int> BulkSetArchivedAsync(Guid projectId, IReadOnlyList<Guid> ids, bool archived, CancellationToken ct = default);

    /// <summary>Archives settled (completed/cancelled) issues last touched before cutoff (project auto-archive).</summary>
    Task<int> ArchiveSettledBeforeAsync(Guid projectId, DateTime cutoff, CancellationToken ct = default);

    /// <summary>Moves still-active issues last touched before cutoff into the project's lowest-sequence cancelled state (project auto-close).</summary>
    Task<int> CloseInactiveBeforeAsync(Guid projectId, DateTime cutoff, CancellationToken ct = default);

    /// <summary>Xoá mềm một issue.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Flips is_epic. Promotion clears parent_id; demotion only matches when no child work items exist. Returns rows affected.</summary>
    Task<int> SetIsEpicAsync(Guid id, Guid userId, bool toEpic, CancellationToken ct = default);

    /// <summary>Renumbers sort_order to match the order of ids (1024, 2048, ...).</summary>
    Task ReorderAsync(Guid projectId, IReadOnlyList<Guid> ids, CancellationToken ct = default);

    /// <summary>Rehomes an issue into another project (fresh sequence id, project-scoped fields/associations reset). Returns the new sequence id.</summary>
    Task<int> MoveToProjectAsync(Guid issueId, Guid targetProjectId, Guid userId, CancellationToken ct = default);

    /// <summary>Lưu một phiên bản mô tả của issue.</summary>
    Task CreateDescriptionVersionAsync(Guid issueId, string? html, Guid userId, CancellationToken ct = default);

    /// <summary>Liệt kê các phiên bản mô tả, mới nhất trước.</summary>
    Task<List<DescriptionVersion>> ListDescriptionVersionsAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Lấy một phiên bản mô tả theo id.</summary>
    Task<DescriptionVersion?> GetDescriptionVersionAsync(Guid versionId, CancellationToken ct = default);

    /// <summary>Thêm người nhận cho issue.</summary>
    Task AddAssigneeAsync(Guid issueId, Guid assigneeId, Guid projectId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Gỡ người nhận khỏi issue.</summary>
    Task RemoveAssigneeAsync(Guid issueId, Guid assigneeId, CancellationToken ct = default);

    /// <summary>Replaces the whole assignee set atomically.</summary>
    Task ReplaceAssigneesAsync(Guid issueId, IEnumerable<Guid> assigneeIds, Guid projectId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Thay toàn bộ nhãn của issue trong một transaction.</summary>
    Task ReplaceLabelsAsync(Guid issueId, IEnumerable<Guid> labelIds, Guid projectId, Guid workspaceId, CancellationToken ct = default);

    /// <summary>Liệt kê các quan hệ của issue.</summary>
    Task<List<IssueRelationRow>> ListRelationsForIssueAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Kiểm tra quan hệ giữa hai issue đã tồn tại hay chưa.</summary>
    Task<bool> RelationExistsAsync(Guid issueId, Guid relatedId, string type, CancellationToken ct = default);

    /// <summary>Inserts the forward and reverse rows atomically.</summary>
    Task CreateRelationPairAsync(Guid issueId, Guid projectId, Guid workspaceId, string type, Guid relatedId, Guid relatedProjectId, Guid relatedWorkspaceId, string reverseType, Guid userId, CancellationToken ct = default);

    /// <summary>Xoá một quan hệ giữa hai issue.</summary>
    Task DeleteRelationAsync(Guid issueId, Guid relatedId, string type, CancellationToken ct = default);

    /// <summary>Liệt kê các liên kết của issue.</summary>
    Task<List<IssueLink>> ListLinksAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>Thêm một liên kết vào issue.</summary>
    Task CreateLinkAsync(IssueLink l, CancellationToken ct = default);

    /// <summary>Lấy liên kết theo id.</summary>
    Task<IssueLink?> GetLinkAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lưu thay đổi của liên kết.</summary>
    Task UpdateLinkAsync(IssueLink l, CancellationToken ct = default);

    /// <summary>Xoá một liên kết.</summary>
    Task DeleteLinkAsync(Guid id, CancellationToken ct = default);

    /// <summary>Liệt kê cảm xúc của issue.</summary>
    Task<List<Reaction>> ListReactionsAsync(Guid issueId, CancellationToken ct = default);

    /// <summary>False when the unique (issue, reaction, actor) constraint rejected the row.</summary>
    Task<bool> AddReactionAsync(Reaction r, CancellationToken ct = default);

    /// <summary>Gỡ một cảm xúc của người dùng khỏi issue.</summary>
    Task RemoveReactionAsync(Guid issueId, Guid actorId, string reaction, CancellationToken ct = default);
}
