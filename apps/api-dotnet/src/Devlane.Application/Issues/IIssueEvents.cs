using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>
/// Điểm móc tuỳ chọn cho tính năng khác (thông báo, webhook, realtime). Đăng ký bao nhiêu bản cũng được
/// (services.AddSingleton&lt;IIssueEvents, MyImpl&gt;()); mặc định mọi hàm không làm gì và lỗi bị bỏ qua để không làm hỏng thao tác của người dùng.
/// </summary>
public interface IIssueEvents
{
    /// <summary>Được gọi khi một issue được tạo; mặc định không làm gì.</summary>
    Task IssueCreatedAsync(Issue issue, Guid actor, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Được gọi khi một trường của issue thay đổi; mặc định không làm gì.</summary>
    Task IssueFieldChangedAsync(Issue issue, Guid actor, string field, string oldValue, string newValue, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Được gọi khi issue đổi trạng thái; mặc định không làm gì.</summary>
    Task IssueStateChangedAsync(Issue issue, Guid actor, Guid? prevState, Guid? newState, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Được gọi khi issue được giao cho người nhận; mặc định không làm gì.</summary>
    Task IssueAssignedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> assignees, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Được gọi khi người dùng được nhắc đến trong issue; mặc định không làm gì.</summary>
    Task IssueMentionedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> mentioned, string where, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Được gọi khi issue có bình luận mới; mặc định không làm gì.</summary>
    Task IssueCommentedAsync(Issue issue, Guid actor, string comment, IReadOnlyList<Guid> mentioned, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Được gọi khi issue bị xoá; mặc định không làm gì.</summary>
    Task IssueDeletedAsync(Guid issueId, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Planning poker round started: receivers are the project members asked to estimate.</summary>
    Task IssuePokerStartedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> receivers, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Webhook event "issue" with action created|updated|deleted (not raised for drafts).</summary>
    Task IssueWebhookAsync(Issue issue, string action, CancellationToken ct) => Task.CompletedTask;
}
