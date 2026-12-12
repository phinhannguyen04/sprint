using Devlane.Domain.Issues;

namespace Devlane.Application.Issues;

/// <summary>Bình luận và reaction của bình luận.</summary>
public sealed class CommentService(
    ICommentStore comments, ICommentReactionStore reactions, IssueService issueSvc, IIssueStore issues, IIssueSubscriberStore subs,
    IEnumerable<IIssueEvents> events, ILogger<CommentService> log)
{
    /// <summary>Lấy issue thuộc project sau khi kiểm tra quyền.</summary>
    private async Task<Issue> IssueInProjectAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await issueSvc.EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var issue = await issues.GetByIdAsync(issueId, ct);
        if (issue is null || issue.ProjectId != projectId)
        {
            throw new IssueException(IssueError.CommentNotFound);
        }
        return issue;
    }

    /// <summary>Liệt kê bình luận của issue.</summary>
    public async Task<List<IssueComment>> ListAsync(string slug, Guid projectId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await IssueInProjectAsync(slug, projectId, issueId, userId, ct);
        return await comments.ListByIssueAsync(issueId, ct);
    }

    /// <summary>Tạo bình luận mới trên issue.</summary>
    public async Task<IssueComment> CreateAsync(string slug, Guid projectId, Guid issueId, Guid userId, string comment, string access, CancellationToken ct)
    {
        var issue = await IssueInProjectAsync(slug, projectId, issueId, userId, ct);
        if (access != "INTERNAL" && access != "EXTERNAL")
        {
            access = "INTERNAL";
        }
        var c = new IssueComment
        {
            Id = Guid.NewGuid(),
            IssueId = issueId,
            ProjectId = projectId,
            WorkspaceId = issue.WorkspaceId,
            CommentText = comment,
            Access = access,
            CreatedById = userId,
        };
        await comments.CreateAsync(c, ct);
        var mentioned = Mentions.Parse(comment);
        foreach (var u in new[] { userId }.Concat(mentioned))
        {
            try
            {
                await subs.SubscribeAsync(issue.Id, u, issue.ProjectId, issue.WorkspaceId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("auto-subscribe failed: {Error}", ex.Message);
            }
        }
        foreach (var e in events)
        {
            try
            {
                await e.IssueCommentedAsync(issue, userId, comment, mentioned, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("comment hook failed: {Error}", ex.Message);
            }
        }
        await issueSvc.RecordActivityAsync(issue, userId, "comment_added", "", "", ct);
        return c;
    }

    /// <summary>Lấy một bình luận thuộc project.</summary>
    public async Task<IssueComment> GetAsync(string slug, Guid projectId, Guid commentId, Guid userId, CancellationToken ct)
    {
        await issueSvc.EnsureProjectAccessAsync(slug, projectId, userId, ct);
        var c = await comments.GetByIdAsync(commentId, ct);
        if (c is null || c.ProjectId != projectId)
        {
            throw new IssueException(IssueError.CommentNotFound);
        }
        return c;
    }

    /// <summary>Sửa bình luận; chỉ người tạo được sửa.</summary>
    public async Task<IssueComment> UpdateAsync(string slug, Guid projectId, Guid commentId, Guid userId, string comment, CancellationToken ct)
    {
        var c = await GetAsync(slug, projectId, commentId, userId, ct);
        if (c.CreatedById != userId)
        {
            throw new IssueException(IssueError.CommentNotFound);
        }
        c.CommentText = comment;
        await comments.UpdateAsync(c, ct);
        if (await issues.GetByIdAsync(c.IssueId, ct) is { } issue)
        {
            await issueSvc.RecordActivityAsync(issue, userId, "comment_updated", "", "", ct);
        }
        return c;
    }

    /// <summary>Xoá bình luận; chỉ người tạo được xoá.</summary>
    public async Task DeleteAsync(string slug, Guid projectId, Guid commentId, Guid userId, CancellationToken ct)
    {
        var c = await GetAsync(slug, projectId, commentId, userId, ct);
        if (c.CreatedById != userId)
        {
            throw new IssueException(IssueError.CommentNotFound);
        }
        await comments.SoftDeleteAsync(commentId, ct);
        if (await issues.GetByIdAsync(c.IssueId, ct) is { } issue)
        {
            await issueSvc.RecordActivityAsync(issue, userId, "comment_removed", "", "", ct);
        }
    }

    /// <summary>Liệt kê cảm xúc (reaction) của bình luận.</summary>
    public async Task<List<Reaction>> ListReactionsAsync(string slug, Guid projectId, Guid commentId, Guid userId, CancellationToken ct)
    {
        await GetAsync(slug, projectId, commentId, userId, ct);
        return await reactions.ListByCommentAsync(commentId, ct);
    }

    /// <summary>Thêm một cảm xúc vào bình luận.</summary>
    public async Task<Reaction> AddReactionAsync(string slug, Guid projectId, Guid commentId, Guid userId, string emoji, CancellationToken ct)
    {
        var c = await GetAsync(slug, projectId, commentId, userId, ct);
        var r = new Reaction { Id = Guid.NewGuid(), TargetId = c.Id, ReactionName = emoji, ActorId = userId, ProjectId = c.ProjectId, WorkspaceId = c.WorkspaceId };
        if (!await reactions.AddAsync(r, ct))
        {
            throw new IssueException(IssueError.ReactionExists);
        }
        return r;
    }

    /// <summary>Gỡ cảm xúc của người dùng khỏi bình luận.</summary>
    public async Task RemoveReactionAsync(string slug, Guid projectId, Guid commentId, Guid userId, string emoji, CancellationToken ct)
    {
        await GetAsync(slug, projectId, commentId, userId, ct);
        await reactions.RemoveAsync(commentId, userId, emoji, ct);
    }
}
