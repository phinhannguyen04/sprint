using Devlane.Application.Common;
using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Issues;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Issues;

/// <summary>
/// Nghiệp vụ work item. Tính năng khác có thể dùng <see cref="GetAsync"/> (đã kiểm tra quyền, đủ dữ liệu), <see cref="ListAsync"/>,
/// <see cref="RecordActivityAsync"/>, <see cref="CreateAsync"/>, <see cref="UpdateAsync"/>, <see cref="DeleteAsync"/>.
/// </summary>
public sealed class IssueService(
    IIssueStore issues, ProjectService projects, IWorkspaceStore workspaces, IStateStore states, ILabelStore labels,
    IIssueActivityStore activity, IIssueSubscriberStore subs, IEnumerable<IIssueEvents> events, ILogger<IssueService> log)
{
    private static readonly HashSet<string> ValidPriorities = ["urgent", "high", "medium", "low", "none"];

    // ---- access ----

    /// <summary>Kiểm tra quyền truy cập project, chuyển lỗi thành lỗi từ chối.</summary>
    public async Task<ProjectAccess> EnsureProjectAccessAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        try
        {
            return await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        }
        catch (ServiceException<ProjectError>)
        {
            throw new IssueException(IssueError.Denied);
        }
    }

    /// <summary>Kiểm tra thành viên workspace; không phải thì ném WorkspaceDenied.</summary>
    public async Task<Workspace> EnsureWorkspaceAccessAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await workspaces.GetBySlugAsync(slug, ct);
        if (w is null || await workspaces.GetMemberRoleAsync(w.Id, userId, ct) is null)
        {
            throw new IssueException(IssueError.WorkspaceDenied);
        }
        return w;
    }

    /// <summary>Access-checks the caller and returns the issue (without hydrated id lists), ensuring it belongs to projectId.</summary>
    public async Task<Issue> IssueForAccessAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var issue = await issues.GetByIdAsync(issueId, ct);
        if (issue is null || issue.ProjectId != projectId)
        {
            throw new IssueException(IssueError.IssueNotFound);
        }
        return issue;
    }

    /// <summary>Gọi một hàm trên mọi bộ nhận sự kiện issue, lỗi chỉ được ghi log.</summary>
    private async Task EmitAsync(Func<IIssueEvents, Task> f)
    {
        foreach (var e in events)
        {
            try
            {
                await f(e);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("issue event hook failed: {Error}", ex.Message);
            }
        }
    }

    /// <summary>Phát sự kiện webhook cho issue, bỏ qua issue nháp.</summary>
    private Task WebhookAsync(Issue issue, string action, CancellationToken ct) =>
        issue.IsDraft ? Task.CompletedTask : EmitAsync(e => e.IssueWebhookAsync(issue, action, ct));

    /// <summary>Writes one issue_activities row (verb=updated). Best-effort: failures are logged and never fail the caller.</summary>
    public async Task RecordActivityAsync(Issue issue, Guid userId, string field, string oldVal, string newVal, CancellationToken ct = default)
    {
        try
        {
            await activity.CreateAsync(new IssueActivity
            {
                IssueId = issue.Id,
                ProjectId = issue.ProjectId,
                WorkspaceId = issue.WorkspaceId,
                Verb = "updated",
                Field = field,
                OldValue = oldVal == "" ? null : oldVal,
                NewValue = newVal == "" ? null : newVal,
                ActorId = userId,
                CreatedById = userId,
            }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning("record activity failed: {Error}", ex.Message);
        }
    }

    /// <summary>Tự đăng ký theo dõi issue cho các người dùng.</summary>
    private async Task AutoSubscribeAsync(Issue issue, IEnumerable<Guid> userIds, CancellationToken ct)
    {
        foreach (var u in userIds)
        {
            if (u == Guid.Empty)
            {
                continue;
            }
            try
            {
                await subs.SubscribeAsync(issue.Id, u, issue.ProjectId, issue.WorkspaceId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("auto-subscribe failed: {Error}", ex.Message);
            }
        }
    }

    /// <summary>Kiểm tra trạng thái, nhãn, người nhận và issue cha có hợp lệ trong project.</summary>
    private async Task ValidateRelationsAsync(Guid projectId, Guid workspaceId, Guid selfId, Guid? stateId, List<Guid>? labelIds,
        List<Guid>? assigneeIds, Guid? parentId, CancellationToken ct)
    {
        if (stateId is { } sid)
        {
            var st = await states.GetByIdAsync(sid, ct);
            if (st is null || st.ProjectId != projectId)
            {
                throw new IssueException(IssueError.InvalidState);
            }
        }
        if (labelIds is { Count: > 0 })
        {
            foreach (var id in labelIds)
            {
                var l = await labels.GetByIdAsync(id, ct);
                if (l is null || l.ProjectId is null || l.ProjectId != projectId)
                {
                    throw new IssueException(IssueError.InvalidLabel);
                }
            }
        }
        if (parentId is { } pid)
        {
            if (pid == selfId)
            {
                throw new IssueException(IssueError.InvalidParent);
            }
            var parent = await issues.GetByIdAsync(pid, ct);
            if (parent is null || parent.ProjectId != projectId)
            {
                throw new IssueException(IssueError.InvalidParent);
            }
        }
        if (assigneeIds is not null)
        {
            foreach (var id in assigneeIds)
            {
                if (await workspaces.GetMemberRoleAsync(workspaceId, id, ct) is null)
                {
                    throw new IssueException(IssueError.InvalidAssignee);
                }
            }
        }
    }

    // ---- reads ----

    /// <summary>Lấy một issue kèm người nhận và nhãn.</summary>
    public async Task<Issue> GetAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await issues.HydrateAsync([issue], ct);
        return issue;
    }

    /// <summary>Liệt kê issue của project.</summary>
    public async Task<List<Issue>> ListAsync(string slug, Guid projectId, Guid userId, int limit, int offset, CancellationToken ct)
    {
        await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var list = await issues.ListByProjectAsync(projectId, limit, offset, ct);
        await issues.HydrateAsync(list, ct);
        return list;
    }

    /// <summary>Liệt kê issue nháp của workspace.</summary>
    public async Task<List<Issue>> ListDraftsForWorkspaceAsync(string slug, Guid userId, int limit, int offset, CancellationToken ct)
    {
        var w = await EnsureWorkspaceAccessAsync(slug, userId, ct);
        var list = await issues.ListDraftsByWorkspaceAsync(w.Id, limit, offset, ct);
        await issues.HydrateAsync(list, ct);
        return list;
    }

    /// <summary>Liệt kê issue đã lưu trữ của project.</summary>
    public async Task<List<Issue>> ListArchivedAsync(string slug, Guid projectId, Guid userId, int limit, int offset, CancellationToken ct)
    {
        await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        return await issues.ListArchivedByProjectAsync(projectId, limit, offset, ct);
    }

    /// <summary>Liệt kê issue đã lưu trữ của workspace.</summary>
    public async Task<List<Issue>> ListArchivedForWorkspaceAsync(string slug, Guid userId, int limit, int offset, CancellationToken ct)
    {
        var w = await EnsureWorkspaceAccessAsync(slug, userId, ct);
        return await issues.ListArchivedByWorkspaceAsync(w.Id, limit, offset, ct);
    }

    // ---- create / update / delete ----

    /// <summary>Tạo issue mới, gán người nhận, nhãn và phát sự kiện.</summary>
    public async Task<Issue> CreateAsync(string slug, Guid projectId, Guid userId, string name, string description, string priority, Guid? stateId,
        List<Guid>? assigneeIds, List<Guid>? labelIds, DateTime? startDate, DateTime? targetDate, Guid? parentId, bool isDraft, CancellationToken ct)
    {
        var access = await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var wsId = access.Workspace.Id;
        await ValidateRelationsAsync(projectId, wsId, Guid.Empty, stateId, labelIds, assigneeIds, parentId, ct);
        var issue = new Issue
        {
            Id = Guid.NewGuid(),
            Name = name,
            ProjectId = projectId,
            WorkspaceId = wsId,
            CreatedById = userId,
            IsDraft = isDraft,
            DescriptionHtml = description == "" ? null : description,
            Priority = priority == "" ? null : priority,
            StartDate = startDate,
            TargetDate = targetDate,
            ParentId = parentId,
            StateId = stateId,
        };
        if (stateId is null && await states.GetDefaultByProjectAsync(projectId, ct) is { } def)
        {
            issue.StateId = def.Id;
        }
        await issues.CreateAsync(issue, ct);

        if (assigneeIds is { Count: > 0 })
        {
            try
            {
                await ReplaceAssigneesCoreAsync(issue, userId, assigneeIds, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("assignees: {Error}", ex.Message);
            }
        }
        if (labelIds is { Count: > 0 })
        {
            try
            {
                await issues.ReplaceLabelsAsync(issue.Id, labelIds, issue.ProjectId, issue.WorkspaceId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("labels: {Error}", ex.Message);
            }
        }
        try
        {
            await activity.CreateAsync(new IssueActivity
            {
                IssueId = issue.Id,
                ProjectId = issue.ProjectId,
                WorkspaceId = issue.WorkspaceId,
                Verb = "created",
                ActorId = userId,
                CreatedById = userId,
            }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning("created activity: {Error}", ex.Message);
        }

        if (!string.IsNullOrEmpty(issue.DescriptionHtml))
        {
            var mentioned = Mentions.Parse(issue.DescriptionHtml);
            if (mentioned.Count > 0)
            {
                await AutoSubscribeAsync(issue, mentioned, ct);
                await EmitAsync(e => e.IssueMentionedAsync(issue, userId, mentioned, "description", ct));
            }
        }
        await EmitAsync(e => e.IssueCreatedAsync(issue, userId, ct));
        await WebhookAsync(issue, "created", ct);
        return issue;
    }

    /// <summary>Cập nhật các trường được gửi lên của issue và ghi nhận thay đổi.</summary>
    public async Task<Issue> UpdateAsync(string slug, Guid projectId, Guid issueId, Guid userId, IssuePatch b, CancellationToken ct)
    {
        var issue = await GetAsync(slug, projectId, issueId, userId, ct);
        await ValidateRelationsAsync(issue.ProjectId, issue.WorkspaceId, issue.Id, b.StateId, b.LabelIds, b.AssigneeIds, b.ParentId, ct);

        var prevName = issue.Name;
        var prevPriority = issue.Priority ?? "";
        var prevStateId = issue.StateId;
        var prevState = GuidText(issue.StateId);
        var prevStart = DateText(issue.StartDate);
        var prevTarget = DateText(issue.TargetDate);
        var prevParent = GuidText(issue.ParentId);
        var prevDescription = issue.DescriptionHtml ?? "";

        var changed = new Dictionary<string, object?> { ["updated_by_id"] = userId };
        if (b.Name is not null)
        {
            issue.Name = b.Name;
            changed["name"] = b.Name;
        }
        if (b.Priority is not null)
        {
            issue.Priority = b.Priority;
            changed["priority"] = b.Priority;
        }
        if (b.Description is not null)
        {
            issue.DescriptionHtml = b.Description;
            changed["description_html"] = b.Description;
        }
        if (b.StateId is { } sid)
        {
            issue.StateId = sid;
            changed["state_id"] = sid;
        }
        if (b.StartDateSet)
        {
            issue.StartDate = b.StartDate;
            changed["start_date"] = b.StartDate;
        }
        if (b.TargetDateSet)
        {
            issue.TargetDate = b.TargetDate;
            changed["target_date"] = b.TargetDate;
        }
        if (b.ParentId is { } par)
        {
            issue.ParentId = par;
            changed["parent_id"] = par;
        }
        if (b.IsDraft is { } dr)
        {
            issue.IsDraft = dr;
            changed["is_draft"] = dr;
        }
        if (!string.IsNullOrEmpty(b.Type))
        {
            issue.Type = b.Type;
            changed["type"] = b.Type;
        }
        if (b.EstimateSet)
        {
            issue.EstimatePointId = b.EstimatePointId;
            changed["estimate_point_id"] = b.EstimatePointId;
        }
        if (b.SortOrder is { } so)
        {
            issue.SortOrder = so;
            changed["sort_order"] = so;
        }

        var descChanged = b.Description is not null && prevDescription != (issue.DescriptionHtml ?? "");
        if (descChanged)
        {
            await issues.CreateDescriptionVersionAsync(issue.Id, prevDescription, userId, ct);
        }
        issue.UpdatedById = userId;
        if (await issues.UpdateFieldsAsync(issue.Id, changed, ct) == 0)
        {
            throw new IssueException(IssueError.IssueNotFound);
        }

        async Task Field(string field, string oldV, string newV)
        {
            await RecordActivityAsync(issue, userId, field, oldV, newV, ct);
            await EmitAsync(e => e.IssueFieldChangedAsync(issue, userId, field, oldV, newV, ct));
        }
        if (b.Name is not null && prevName != issue.Name)
        {
            await Field("name", prevName, issue.Name);
        }
        if (b.Priority is not null && prevPriority != (issue.Priority ?? ""))
        {
            await Field("priority", prevPriority, issue.Priority ?? "");
        }
        if (b.StateId is not null && prevState != GuidText(issue.StateId))
        {
            await RecordActivityAsync(issue, userId, "state", prevState, GuidText(issue.StateId), ct);
            await EmitAsync(e => e.IssueStateChangedAsync(issue, userId, prevStateId, issue.StateId, ct));
        }
        if (b.StartDateSet && prevStart != DateText(issue.StartDate))
        {
            await Field("start_date", prevStart, DateText(issue.StartDate));
        }
        if (b.TargetDateSet && prevTarget != DateText(issue.TargetDate))
        {
            await Field("target_date", prevTarget, DateText(issue.TargetDate));
        }
        if (b.ParentId is not null && prevParent != GuidText(issue.ParentId))
        {
            await Field("parent", prevParent, GuidText(issue.ParentId));
        }

        if (descChanged)
        {
            var prevSet = Mentions.Parse(prevDescription).ToHashSet();
            var added = Mentions.Parse(issue.DescriptionHtml).Where(id => !prevSet.Contains(id)).ToList();
            if (added.Count > 0)
            {
                await AutoSubscribeAsync(issue, added, ct);
                await EmitAsync(e => e.IssueMentionedAsync(issue, userId, added, "description", ct));
            }
        }

        if (b.AssigneeIds is not null)
        {
            var prev = (issue.AssigneeIds ?? []).ToHashSet();
            try
            {
                await ReplaceAssigneesCoreAsync(issue, userId, b.AssigneeIds, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("assignees: {Error}", ex.Message);
            }
            var now = b.AssigneeIds.ToHashSet();
            foreach (var id in now.Where(i => !prev.Contains(i)))
            {
                await RecordActivityAsync(issue, userId, "assignees_added", "", id.ToString(), ct);
            }
            foreach (var id in prev.Where(i => !now.Contains(i)))
            {
                await RecordActivityAsync(issue, userId, "assignees_removed", id.ToString(), "", ct);
            }
        }
        if (b.LabelIds is not null)
        {
            var prev = (issue.LabelIds ?? []).ToHashSet();
            try
            {
                await issues.ReplaceLabelsAsync(issue.Id, b.LabelIds, issue.ProjectId, issue.WorkspaceId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("labels: {Error}", ex.Message);
            }
            var now = b.LabelIds.ToHashSet();
            foreach (var id in now.Where(i => !prev.Contains(i)))
            {
                await RecordActivityAsync(issue, userId, "labels_added", "", id.ToString(), ct);
            }
            foreach (var id in prev.Where(i => !now.Contains(i)))
            {
                await RecordActivityAsync(issue, userId, "labels_removed", id.ToString(), "", ct);
            }
        }
        await WebhookAsync(issue, "updated", ct);
        return issue;
    }

    /// <summary>Xoá mềm issue và phát sự kiện xoá.</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        var issue = await GetAsync(slug, projectId, issueId, userId, ct);
        await issues.SoftDeleteAsync(issueId, ct);
        await EmitAsync(e => e.IssueDeletedAsync(issueId, ct));
        await WebhookAsync(issue, "deleted", ct);
    }

    // ---- assignees ----

    /// <summary>Thay danh sách người nhận và xử lý theo dõi, thông báo cho người mới.</summary>
    private async Task ReplaceAssigneesCoreAsync(Issue issue, Guid userId, List<Guid> assigneeIds, CancellationToken ct)
    {
        var prev = (await issues.ListAssigneesForIssueAsync(issue.Id, ct)).ToHashSet();
        await issues.ReplaceAssigneesAsync(issue.Id, assigneeIds, issue.ProjectId, issue.WorkspaceId, ct);
        var added = assigneeIds.Distinct().Where(i => !prev.Contains(i)).ToList();
        if (added.Count > 0)
        {
            await AutoSubscribeAsync(issue, added, ct);
            await EmitAsync(e => e.IssueAssignedAsync(issue, userId, added, ct));
        }
    }

    /// <summary>Liệt kê người nhận của issue.</summary>
    public async Task<List<Guid>> ListAssigneesAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        return await issues.ListAssigneesForIssueAsync(issueId, ct);
    }

    /// <summary>Thêm một người nhận cho issue.</summary>
    public async Task AddAssigneeAsync(string slug, Guid projectId, Guid issueId, Guid userId, Guid assigneeId, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await issues.AddAssigneeAsync(issue.Id, assigneeId, issue.ProjectId, issue.WorkspaceId, ct);
        await AutoSubscribeAsync(issue, [assigneeId], ct);
        await EmitAsync(e => e.IssueAssignedAsync(issue, userId, [assigneeId], ct));
    }

    /// <summary>Gỡ một người nhận khỏi issue.</summary>
    public async Task RemoveAssigneeAsync(string slug, Guid projectId, Guid issueId, Guid userId, Guid assigneeId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await issues.RemoveAssigneeAsync(issueId, assigneeId, ct);
    }

    /// <summary>Thay toàn bộ người nhận của issue.</summary>
    public async Task ReplaceAssigneesAsync(string slug, Guid projectId, Guid issueId, Guid userId, List<Guid> assigneeIds, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await ReplaceAssigneesCoreAsync(issue, userId, assigneeIds, ct);
    }

    // ---- description versions ----

    /// <summary>Liệt kê lịch sử mô tả của issue.</summary>
    public async Task<List<DescriptionVersion>> ListDescriptionVersionsAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        return await issues.ListDescriptionVersionsAsync(issueId, ct);
    }

    /// <summary>Khôi phục mô tả issue về một phiên bản cũ.</summary>
    public async Task<Issue> RestoreDescriptionVersionAsync(string slug, Guid projectId, Guid issueId, Guid versionId, Guid userId, CancellationToken ct)
    {
        var issue = await GetAsync(slug, projectId, issueId, userId, ct);
        var v = await issues.GetDescriptionVersionAsync(versionId, ct);
        if (v is null || v.IssueId != issue.Id)
        {
            throw new IssueException(IssueError.IssueNotFound);
        }
        if ((v.DescriptionHtml ?? "") == (issue.DescriptionHtml ?? ""))
        {
            return issue;
        }
        await issues.CreateDescriptionVersionAsync(issue.Id, issue.DescriptionHtml, userId, ct);
        issue.DescriptionHtml = v.DescriptionHtml;
        issue.UpdatedById = userId;
        await issues.UpdateFieldsAsync(issue.Id, new() { ["description_html"] = v.DescriptionHtml ?? "", ["updated_by_id"] = userId }, ct);
        return issue;
    }

    // ---- subscriptions ----

    /// <summary>Kiểm tra người dùng có đang theo dõi issue hay không.</summary>
    public async Task<bool> IsSubscribedAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        return await subs.IsSubscribedAsync(issueId, userId, ct);
    }

    /// <summary>Đăng ký theo dõi issue.</summary>
    public async Task SubscribeAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await subs.SubscribeAsync(issue.Id, userId, issue.ProjectId, issue.WorkspaceId, ct);
    }

    /// <summary>Huỷ theo dõi issue.</summary>
    public async Task UnsubscribeAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await subs.UnsubscribeAsync(issueId, userId, ct);
    }

    /// <summary>Liệt kê hoạt động của issue.</summary>
    public async Task<List<IssueActivity>> ListActivitiesAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        return await activity.ListByIssueAsync(issueId, ct);
    }

    // ---- reactions ----

    /// <summary>Liệt kê cảm xúc của issue.</summary>
    public async Task<List<Reaction>> ListReactionsAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        return await issues.ListReactionsAsync(issueId, ct);
    }

    /// <summary>Thêm cảm xúc vào issue.</summary>
    public async Task<Reaction> AddReactionAsync(string slug, Guid projectId, Guid issueId, Guid userId, string emoji, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        var r = new Reaction { Id = Guid.NewGuid(), TargetId = issue.Id, ReactionName = emoji, ActorId = userId, ProjectId = issue.ProjectId, WorkspaceId = issue.WorkspaceId };
        if (!await issues.AddReactionAsync(r, ct))
        {
            throw new IssueException(IssueError.ReactionExists);
        }
        return r;
    }

    /// <summary>Gỡ cảm xúc của người dùng khỏi issue.</summary>
    public async Task RemoveReactionAsync(string slug, Guid projectId, Guid issueId, Guid userId, string emoji, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await issues.RemoveReactionAsync(issueId, userId, emoji, ct);
    }

    // ---- archive / convert / move / bulk ----

    /// <summary>Lưu trữ hoặc bỏ lưu trữ issue.</summary>
    public async Task ArchiveAsync(string slug, Guid projectId, Guid issueId, Guid userId, bool archived, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        await issues.SetArchivedAsync(issueId, archived, ct);
    }

    /// <summary>Chuyển đổi giữa issue thường và epic.</summary>
    public async Task<Issue> ConvertAsync(string slug, Guid projectId, Guid issueId, Guid userId, bool toEpic, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        if (issue.IsEpic == toEpic)
        {
            return issue;
        }
        if (await issues.SetIsEpicAsync(issue.Id, userId, toEpic, ct) == 0)
        {
            throw new IssueException(IssueError.EpicHasChildren);
        }
        var updated = await issues.GetByIdAsync(issue.Id, ct) ?? throw new IssueException(IssueError.IssueNotFound);
        await RecordActivityAsync(updated, userId, "is_epic", (!toEpic).ToString().ToLowerInvariant(), toEpic.ToString().ToLowerInvariant(), ct);
        return updated;
    }

    /// <summary>Chuyển issue sang project khác.</summary>
    public async Task<Issue> MoveAsync(string slug, Guid projectId, Guid issueId, Guid userId, Guid targetProjectId, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        if (targetProjectId == projectId)
        {
            throw new IssueException(IssueError.MoveSameProject);
        }
        await EnsureProjectAccessAsync(slug, targetProjectId, userId, ct);
        await issues.MoveToProjectAsync(issue.Id, targetProjectId, userId, ct);
        var updated = await issues.GetByIdAsync(issue.Id, ct) ?? throw new IssueException(IssueError.IssueNotFound);
        await RecordActivityAsync(updated, userId, "project_id", projectId.ToString(), targetProjectId.ToString(), ct);
        return updated;
    }

    /// <summary>Sắp xếp lại thứ tự issue trong project.</summary>
    public async Task ReorderAsync(string slug, Guid projectId, Guid userId, List<Guid> ids, CancellationToken ct)
    {
        await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        await issues.ReorderAsync(projectId, ids, ct);
    }

    /// <summary>Cập nhật độ ưu tiên hoặc trạng thái cho nhiều issue.</summary>
    public async Task<int> BulkUpdateAsync(string slug, Guid projectId, Guid userId, List<Guid> issueIds, string? priority, Guid? stateId, CancellationToken ct)
    {
        await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        if (priority is not null && !ValidPriorities.Contains(priority))
        {
            throw new IssueException(IssueError.InvalidPriority);
        }
        if (stateId is { } sid)
        {
            var st = await states.GetByIdAsync(sid, ct);
            if (st is null || st.ProjectId != projectId)
            {
                throw new IssueException(IssueError.InvalidState);
            }
        }
        var n = 0;
        Exception? first = null;
        foreach (var id in issueIds)
        {
            try
            {
                await UpdateAsync(slug, projectId, id, userId, new IssuePatch { Priority = priority, StateId = stateId }, ct);
                n++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                first ??= ex;
            }
        }
        if (n == 0 && issueIds.Count > 0 && first is not null)
        {
            throw first is IssueException ? first : new InvalidOperationException("bulk update failed", first);
        }
        return n;
    }

    /// <summary>Lưu trữ hoặc bỏ lưu trữ nhiều issue.</summary>
    public async Task<int> BulkArchiveAsync(string slug, Guid projectId, Guid userId, List<Guid> ids, bool archived, CancellationToken ct)
    {
        await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        return await issues.BulkSetArchivedAsync(projectId, ids, archived, ct);
    }

    /// <summary>Xoá nhiều issue, trả về số lượng đã xoá.</summary>
    public async Task<int> BulkDeleteAsync(string slug, Guid projectId, Guid userId, List<Guid> ids, CancellationToken ct)
    {
        await EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var n = 0;
        Exception? first = null;
        foreach (var id in ids)
        {
            try
            {
                await DeleteAsync(slug, projectId, id, userId, ct);
                n++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                first ??= ex;
            }
        }
        if (n == 0 && ids.Count > 0 && first is not null)
        {
            throw first is IssueException ? first : new InvalidOperationException("bulk delete failed", first);
        }
        return n;
    }

    // ---- relations ----

    /// <summary>Trả về loại quan hệ theo chiều ngược lại.</summary>
    public static string ReverseRelationType(string t) => t switch { "blocking" => "blocked_by", "blocked_by" => "blocking", _ => t };

    /// <summary>Liệt kê quan hệ của issue, nhóm theo loại.</summary>
    public async Task<Dictionary<string, List<IssueResponse>>> ListRelationsAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        var rows = await issues.ListRelationsForIssueAsync(issueId, ct);
        var result = new Dictionary<string, List<IssueResponse>>
        {
            ["blocking"] = [],
            ["blocked_by"] = [],
            ["duplicate"] = [],
            ["relates_to"] = [],
        };
        var related = (await issues.ListByIdsAsync(rows.Select(r => r.RelatedIssueId).Distinct(), ct)).ToDictionary(i => i.Id);
        await issues.HydrateAsync(related.Values.ToList(), ct);
        foreach (var row in rows)
        {
            if (!related.TryGetValue(row.RelatedIssueId, out var rel))
            {
                continue; // related issue deleted: skip stale row
            }
            if (!result.TryGetValue(row.RelationType, out var l))
            {
                result[row.RelationType] = l = [];
            }
            l.Add(rel.ToResponse());
        }
        return result;
    }

    /// <summary>Tạo quan hệ giữa issue và các issue khác, gồm cả chiều ngược.</summary>
    public async Task<List<Issue>> CreateRelationsAsync(string slug, Guid projectId, Guid issueId, Guid userId, string relationType, List<Guid> relatedIds, CancellationToken ct)
    {
        var issue = await GetAsync(slug, projectId, issueId, userId, ct);
        var reverse = ReverseRelationType(relationType);
        var added = new List<Issue>();
        foreach (var relId in relatedIds)
        {
            var rel = await issues.GetByIdAsync(relId, ct);
            if (rel is null)
            {
                continue;
            }
            if (rel.WorkspaceId != issue.WorkspaceId)
            {
                continue;
            }
            if (await issues.RelationExistsAsync(issueId, relId, relationType, ct))
            {
                continue;
            }
            await issues.CreateRelationPairAsync(issueId, issue.ProjectId, issue.WorkspaceId, relationType, relId, rel.ProjectId, rel.WorkspaceId, reverse, userId, ct);
            await issues.HydrateAsync([rel], ct);
            added.Add(rel);
            await RecordActivityAsync(issue, userId, "relation_added", "", relationType + ":" + relId, ct);
        }
        return added;
    }

    /// <summary>Xoá quan hệ giữa hai issue ở cả hai chiều.</summary>
    public async Task RemoveRelationAsync(string slug, Guid projectId, Guid issueId, Guid userId, string relationType, Guid relatedId, CancellationToken ct)
    {
        var issue = await GetAsync(slug, projectId, issueId, userId, ct);
        await issues.DeleteRelationAsync(issueId, relatedId, relationType, ct);
        try
        {
            await issues.DeleteRelationAsync(relatedId, issueId, ReverseRelationType(relationType), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogDebug("reverse relation cleanup: {Error}", ex.Message);
        }
        await RecordActivityAsync(issue, userId, "relation_removed", relationType + ":" + relatedId, "", ct);
    }

    // ---- links ----

    /// <summary>Lấy nhãn hiển thị của liên kết: tiêu đề hoặc URL.</summary>
    private static string LinkLabel(IssueLink l) => l.Title != "" ? l.Title : l.Url;

    /// <summary>Liệt kê liên kết của issue.</summary>
    public async Task<List<IssueLink>> ListLinksAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        return await issues.ListLinksAsync(issueId, ct);
    }

    /// <summary>Thêm liên kết vào issue.</summary>
    public async Task<IssueLink> CreateLinkAsync(string slug, Guid projectId, Guid issueId, Guid userId, string title, string url, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        var l = new IssueLink { Id = Guid.NewGuid(), Title = title, Url = url, IssueId = issue.Id, ProjectId = issue.ProjectId, WorkspaceId = issue.WorkspaceId, CreatedById = userId };
        await issues.CreateLinkAsync(l, ct);
        await RecordActivityAsync(issue, userId, "link_added", "", LinkLabel(l), ct);
        return l;
    }

    /// <summary>Cập nhật một liên kết của issue.</summary>
    public async Task<IssueLink> UpdateLinkAsync(string slug, Guid projectId, Guid issueId, Guid linkId, Guid userId, string title, string url, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        var l = await issues.GetLinkAsync(linkId, ct);
        if (l is null || l.IssueId != issueId)
        {
            throw new IssueException(IssueError.IssueNotFound);
        }
        if (title != "")
        {
            l.Title = title;
        }
        if (url != "")
        {
            l.Url = url;
        }
        await issues.UpdateLinkAsync(l, ct);
        await RecordActivityAsync(issue, userId, "link_updated", "", LinkLabel(l), ct);
        return l;
    }

    /// <summary>Xoá một liên kết của issue.</summary>
    public async Task DeleteLinkAsync(string slug, Guid projectId, Guid issueId, Guid linkId, Guid userId, CancellationToken ct)
    {
        var issue = await IssueForAccessAsync(slug, projectId, issueId, userId, ct);
        var l = await issues.GetLinkAsync(linkId, ct);
        if (l is null || l.IssueId != issueId)
        {
            throw new IssueException(IssueError.IssueNotFound);
        }
        await issues.DeleteLinkAsync(linkId, ct);
        await RecordActivityAsync(issue, userId, "link_removed", LinkLabel(l), "", ct);
    }

    /// <summary>Ngày ở dạng ghi vào lịch sử hoạt động, rỗng nếu không có.</summary>
    private static string DateText(DateTime? d) => d is null ? "" : d.Value.ToString("yyyy-MM-dd");

    /// <summary>Id ở dạng ghi vào lịch sử hoạt động, rỗng nếu không có.</summary>
    private static string GuidText(Guid? g) => g is null || g == Guid.Empty ? "" : g.Value.ToString();
}
