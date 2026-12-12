using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Devlane.Application.Issues;
using Devlane.Application.Projects;
using Devlane.Application.Users;
using Devlane.Application.Workspaces;
using Devlane.Domain.Issues;
using Devlane.Domain.Notifications;

namespace Devlane.Application.Notifications;

/// <summary>
/// In-app part of Go service.NotificationService fan-out (IssueAssigned/Mentioned/Commented/StateChanged/FieldChanged/Deleted/Poker).
/// Receivers = assignees ∪ creator ∪ subscribers (+ mentioned), minus the actor, minus non-workspace-members; preference gating and the
/// realtime push happen in <see cref="NotificationService.EmitAsync"/>. Email and Slack fan-out are not ported.
/// </summary>
public sealed partial class IssueNotifications(
    NotificationService notifications, IUserStore users, IProjectStore projects, IStateStore states,
    IIssueStore issues, IIssueSubscriberStore subs, IWorkspaceStore workspaces, ILogger<IssueNotifications> log) : IIssueEvents
{
    /// <summary>Biểu thức chính quy tìm thẻ HTML.</summary>
    [GeneratedRegex("<[^>]*>")] private static partial Regex TagRx();

    /// <inheritdoc />
    public Task IssueAssignedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> assignees, CancellationToken ct) =>
        Emit(issue, assignees, actor, NotifSender.Assigned, ct);

    /// <inheritdoc />
    public Task IssueMentionedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> mentioned, string where, CancellationToken ct) =>
        Emit(issue, mentioned, actor, NotifSender.Mentioned, ct, context: where);

    /// <inheritdoc />
    public async Task IssueCommentedAsync(Issue issue, Guid actor, string comment, IReadOnlyList<Guid> mentioned, CancellationToken ct)
    {
        var receivers = (await ReceiversAsync(issue, ct)).Concat(mentioned).ToList();
        var preview = TagRx().Replace(comment ?? "", "").Trim();
        if (preview.Length > 140)
        {
            preview = preview[..140];
        }
        await Emit(issue, receivers, actor, NotifSender.Commented, ct, preview: preview, context: "comment", mentionSet: mentioned.ToHashSet());
    }

    /// <inheritdoc />
    public async Task IssueStateChangedAsync(Issue issue, Guid actor, Guid? prevState, Guid? newState, CancellationToken ct) =>
        await Emit(issue, await ReceiversAsync(issue, ct), actor, NotifSender.StateChanged, ct,
            field: "state", before: await StateName(prevState, ct), after: await StateName(newState, ct));

    /// <inheritdoc />
    public async Task IssueFieldChangedAsync(Issue issue, Guid actor, string field, string oldValue, string newValue, CancellationToken ct)
    {
        if (field == "")
        {
            return;
        }
        await Emit(issue, await ReceiversAsync(issue, ct), actor, NotifSender.Subscribed, ct, field: field, before: oldValue, after: newValue);
    }

    /// <inheritdoc />
    public Task IssuePokerStartedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> receivers, CancellationToken ct) =>
        Emit(issue, receivers, actor, NotifSender.Poker, ct);

    /// <summary>Drop inbox rows pointing at the deleted issue so users don't land on a 404.</summary>
    public async Task IssueDeletedAsync(Guid issueId, CancellationToken ct)
    {
        try
        {
            await notifications.DeleteByEntityAsync(issueId, ct);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "notification cleanup on issue delete failed for {IssueId}", issueId);
        }
    }

    /// <summary>Lấy những người cần nhận thông báo của issue: người nhận việc, người tạo và người theo dõi.</summary>
    private async Task<List<Guid>> ReceiversAsync(Issue issue, CancellationToken ct)
    {
        var r = new List<Guid>(await issues.ListAssigneesForIssueAsync(issue.Id, ct));
        if (issue.CreatedById is { } c)
        {
            r.Add(c);
        }
        r.AddRange(await subs.ListByIssueAsync(issue.Id, ct));
        return r;
    }

    /// <summary>Lấy tên trạng thái theo id, rỗng nếu không có.</summary>
    private async Task<string> StateName(Guid? id, CancellationToken ct) =>
        id is { } g && g != Guid.Empty && await states.GetByIdAsync(g, ct) is { } s ? s.Name : "";

    /// <summary>Tạo và gửi thông báo cho các thành viên hợp lệ, không gửi cho người thực hiện.</summary>
    private async Task Emit(Issue issue, IEnumerable<Guid> receivers, Guid actor, string sender, CancellationToken ct,
        string field = "", string before = "", string after = "", string preview = "", string context = "", HashSet<Guid>? mentionSet = null)
    {
        try
        {
            var allowed = new List<Guid>();
            foreach (var id in receivers.Distinct().Where(x => x != Guid.Empty && x != actor))
            {
                if (await workspaces.GetMemberRoleAsync(issue.WorkspaceId, id, ct) is not null)
                {
                    allowed.Add(id);
                }
            }
            if (allowed.Count == 0)
            {
                return;
            }

            var actorName = await ActorName(actor, ct);
            var ident = (await projects.GetByIdAsync(issue.ProjectId, ct))?.Identifier is { Length: > 0 } p ? p : "ISSUE";
            var issueRef = $"{ident}-{issue.SequenceId}";

            // Mentioned receivers of a comment get sender=mentioned (one template per effective sender).
            foreach (var group in allowed.GroupBy(id => mentionSet?.Contains(id) == true ? NotifSender.Mentioned : sender))
            {
                var msg = new JsonObject
                {
                    ["actor"] = new JsonObject { ["id"] = actor.ToString(), ["display_name"] = actorName },
                    ["issue"] = new JsonObject { ["id"] = issue.Id.ToString(), ["name"] = issue.Name, ["sequence_id"] = issue.SequenceId, ["project_identifier"] = ident },
                };
                if (field != "")
                {
                    msg["field"] = field;
                }
                if (before != "")
                {
                    msg["before"] = before;
                }
                if (after != "")
                {
                    msg["after"] = after;
                }
                if (preview != "")
                {
                    msg["comment_preview"] = preview;
                }
                if (context != "")
                {
                    msg["context"] = context;
                }
                await notifications.EmitAsync(group, new Notification
                {
                    Title = Title(group.Key, actorName, issueRef, field, before, after),
                    Message = msg.ToJsonString(),
                    Sender = group.Key,
                    WorkspaceId = issue.WorkspaceId,
                    ProjectId = issue.ProjectId,
                    TriggeredById = actor,
                    EntityIdentifier = issue.Id,
                    EntityName = "issue",
                }, ct);
            }
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "notification fan-out failed for issue {IssueId}", issue.Id);
        }
    }

    /// <summary>Lấy tên hiển thị của người thực hiện hành động.</summary>
    private async Task<string> ActorName(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty || await users.GetByIdAsync(id, ct) is not { } u)
        {
            return "Someone";
        }
        if (!string.IsNullOrEmpty(u.DisplayName))
        {
            return u.DisplayName;
        }
        var full = $"{u.FirstName} {u.LastName}".Trim();
        return full != "" ? full : u.Username != "" ? u.Username : "Someone";
    }

    /// <summary>Tạo tiêu đề thông báo theo loại sự kiện.</summary>
    private static string Title(string sender, string actor, string issueRef, string field, string before, string after) => sender switch
    {
        NotifSender.Assigned => $"{actor} assigned you to {issueRef}",
        NotifSender.Mentioned => $"{actor} mentioned you in {issueRef}",
        NotifSender.Commented => $"{actor} commented on {issueRef}",
        NotifSender.Poker => $"{actor} started planning poker on {issueRef} — cast your estimate",
        NotifSender.StateChanged => before != "" && after != "" ? $"{actor} moved {issueRef} from {before} to {after}"
            : after != "" ? $"{actor} set {issueRef} state to {after}" : $"{actor} changed the state of {issueRef}",
        NotifSender.Subscribed => before != "" && after != "" ? $"{actor} changed {Human(field)} of {issueRef} from {before} to {after}"
            : after != "" ? $"{actor} set {Human(field)} of {issueRef} to {after}" : $"{actor} updated {Human(field)} on {issueRef}",
        _ => $"{actor} updated {issueRef}",
    };

    /// <summary>Chuyển tên trường thành cách gọi dễ đọc.</summary>
    private static string Human(string f) => f switch { "start_date" => "start date", "target_date" => "due date", "name" => "title", _ => f };
}
