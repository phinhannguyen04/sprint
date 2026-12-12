using System.Net;
using System.Text.Json;
using Devlane.Application.Integrations.GitHub;
using Devlane.Application.Projects;
using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Port of service.GithubEventService: turns inbound GitHub webhook events into Devlane state.</summary>
public sealed class GithubEventService(IGithubStore github, IIntegrationStore integrations, IProjectStore projects, IIssueTouchStore issues,
    IntegrationService intSvc, ILogger<GithubEventService> log)
{
    /// <summary>Entry point after signature verification. Errors are recorded in github_webhook_events and returned (callers still answer 200).</summary>
    public async Task HandleAsync(string ev, string deliveryId, byte[] payload, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(deliveryId))
        {
            throw new InvalidOperationException("missing X-GitHub-Delivery header");
        }
        if (await github.EventExistsAsync(deliveryId, ct))
        {
            return; // idempotent: GitHub may retry
        }

        string action = "";
        long? installationId = null;
        string repoFull = "";
        string payloadJson;
        try
        {
            using var doc = JsonDocument.Parse(payload);
            payloadJson = doc.RootElement.ValueKind == JsonValueKind.Object
                ? System.Text.Encoding.UTF8.GetString(payload)
                : JsonSerializer.Serialize(new Dictionary<string, string> { ["_raw"] = System.Text.Encoding.UTF8.GetString(payload) });
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                var r = doc.RootElement;
                if (r.TryGetProperty("action", out var a) && a.ValueKind == JsonValueKind.String)
                {
                    action = a.GetString() ?? "";
                }
                if (r.TryGetProperty("installation", out var i) && i.ValueKind == JsonValueKind.Object && i.TryGetProperty("id", out var iid) && iid.TryGetInt64(out var l))
                {
                    installationId = l;
                }
                if (r.TryGetProperty("repository", out var rp) && rp.ValueKind == JsonValueKind.Object && rp.TryGetProperty("full_name", out var fn) && fn.ValueKind == JsonValueKind.String)
                {
                    repoFull = fn.GetString() ?? "";
                }
            }
        }
        catch (JsonException)
        {
            payloadJson = JsonSerializer.Serialize(new Dictionary<string, string> { ["_raw"] = System.Text.Encoding.UTF8.GetString(payload) });
        }

        var rowId = Guid.NewGuid();
        // A concurrent duplicate delivery loses the race on the unique delivery_id: the winner already runs the side effects.
        if (!await github.CreateEventAsync(rowId, deliveryId, ev, action, installationId, repoFull, payloadJson, ct))
        {
            return;
        }

        string status = "processed";
        string? err = null;
        Exception? failure = null;
        try
        {
            await DispatchAsync(ev, payload, action, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            status = "error";
            err = e.Message;
            failure = e;
            log.LogWarning("github webhook handler failed event={Event} delivery_id={Delivery} error={Error}", ev, deliveryId, e.Message);
        }
        await github.MarkEventProcessedAsync(rowId, status, err, ct);
        if (failure is not null)
        {
            throw failure;
        }
    }

    /// <summary>Chuyển sự kiện webhook GitHub tới hàm xử lý tương ứng.</summary>
    private Task DispatchAsync(string ev, byte[] payload, string action, CancellationToken ct) => ev switch
    {
        "installation" => HandleInstallationAsync(payload, ct),
        "installation_repositories" => HandleInstallationReposAsync(payload),
        "pull_request" => HandlePullRequestAsync(payload, action, ct),
        "issue_comment" => HandleIssueCommentAsync(payload, action, ct),
        "push" => HandlePushAsync(payload, ct),
        _ => Task.CompletedTask, // ping + unknown events: accepted, no-op
    };

    /// <summary>Xử lý sự kiện installation: cập nhật hoặc gỡ liên kết với workspace.</summary>
    private async Task HandleInstallationAsync(byte[] payload, CancellationToken ct)
    {
        var e = JsonSerializer.Deserialize<GhInstallationEvent>(payload) ?? new();
        var wi = await integrations.GetWiByInstallationAsync(e.Installation.Id, ct);
        if (wi is null)
        {
            return; // not linked to a workspace yet
        }
        switch (e.Action)
        {
            case "created" or "new_permissions_accepted":
                var changed = false;
                if (string.IsNullOrEmpty(wi.AccountLogin) && e.Installation.Account.Login != "")
                {
                    wi.AccountLogin = e.Installation.Account.Login;
                    changed = true;
                }
                if (string.IsNullOrEmpty(wi.AccountType) && e.Installation.Account.Type != "")
                {
                    wi.AccountType = e.Installation.Account.Type;
                    changed = true;
                }
                if (string.IsNullOrEmpty(wi.AccountAvatarUrl) && e.Installation.Account.AvatarUrl != "")
                {
                    wi.AccountAvatarUrl = e.Installation.Account.AvatarUrl;
                    changed = true;
                }
                if (wi.SuspendedAt is not null)
                {
                    wi.SuspendedAt = null;
                    changed = true;
                }
                if (changed)
                {
                    await integrations.UpdateWiAsync(wi, ct);
                }
                break;
            case "suspend":
                await integrations.MarkSuspendedAsync(wi.Id, true, ct);
                break;
            case "unsuspend":
                await integrations.MarkSuspendedAsync(wi.Id, false, ct);
                break;
            case "deleted":
                if (await intSvc.GitHubClientAsync(ct) is { } client)
                {
                    client.InvalidateInstallation(e.Installation.Id);
                }
                await integrations.DeleteWiAsync(wi.Id, ct);
                break;
        }
    }

    /// <summary>Ghi log khi danh sách repository của installation thay đổi.</summary>
    private Task HandleInstallationReposAsync(byte[] payload)
    {
        var e = JsonSerializer.Deserialize<GhInstallationReposEvent>(payload) ?? new();
        log.LogInformation("github installation repositories changed installation_id={Id} added={Added} removed={Removed}",
            e.Installation.Id, e.Added?.Count ?? 0, e.Removed?.Count ?? 0);
        return Task.CompletedTask;
    }

    /// <summary>Lấy các liên kết đồng bộ của một repository theo installation còn hoạt động.</summary>
    private async Task<IReadOnlyList<GithubRepositorySyncRow>> SyncsForRepoAsync(long installationId, long repoId, CancellationToken ct)
    {
        var wi = await integrations.GetWiByInstallationAsync(installationId, ct);
        if (wi is null || wi.SuspendedAt is not null)
        {
            return [];
        }
        return await github.ListSyncsByGithubRepoAsync(wi.WorkspaceId, repoId, ct);
    }

    /// <summary>Xử lý sự kiện pull request: phát hiện mã issue và cập nhật liên kết.</summary>
    private async Task HandlePullRequestAsync(byte[] payload, string action, CancellationToken ct)
    {
        var e = JsonSerializer.Deserialize<GhPullRequestEvent>(payload) ?? new();
        if (e.Installation is null)
        {
            return;
        }
        var syncs = await SyncsForRepoAsync(e.Installation.Id, e.Repository.Id, ct);
        if (syncs.Count == 0)
        {
            return;
        }
        var pr = e.PullRequest;
        var state = pr.EffectiveState();
        var refs = RefParse.MergeRefs(RefParse.ExtractRefs(pr.Title), RefParse.ExtractRefs(pr.Body), RefParse.ExtractRefsFromBranch(pr.Head.Ref));
        foreach (var sync in syncs)
        {
            foreach (var r in refs)
            {
                var project = await projects.GetByWorkspaceAndIdentifierAsync(sync.WorkspaceId, r.Identifier, ct);
                if (project is null || project.Id != sync.ProjectId)
                {
                    continue; // another project's sync row handles it
                }
                var issue = await issues.GetByProjectAndSequenceAsync(project.Id, r.Number, ct);
                if (issue is null)
                {
                    continue;
                }
                try
                {
                    await github.UpsertLinkAsync(new GithubIssueSyncRow
                    {
                        RepoIssueId = pr.Number,
                        GithubIssueId = pr.Id,
                        IssueUrl = pr.HtmlUrl,
                        IssueId = issue.Id,
                        RepositorySyncId = sync.Id,
                        ProjectId = sync.ProjectId,
                        WorkspaceId = sync.WorkspaceId,
                        Kind = "pull_request",
                        State = state,
                        Title = pr.Title,
                        Draft = pr.Draft,
                        MergedAt = pr.MergedAt,
                        ClosedAt = pr.ClosedAt,
                        AuthorLogin = pr.User.Login,
                        BaseBranch = pr.Base.Ref,
                        HeadBranch = pr.Head.Ref,
                        DetectionSource = DetectionSource(pr, r),
                    }, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogWarning("github sync upsert failed issue_id={Issue} error={Error}", issue.Id, ex.Message);
                    continue;
                }
                await ApplyPrSideEffectsAsync(sync, issue, pr, action, r.Closes, ct);
            }
        }
    }

    /// <summary>Áp dụng tác động của pull request lên issue: đăng bình luận và chuyển trạng thái nếu được bật.</summary>
    private async Task ApplyPrSideEffectsAsync(GithubRepositorySyncRow sync, IssueHandle issue, GhPullRequest pr, string action, bool closes, CancellationToken ct)
    {
        var body = FormatPrComment(pr, action);
        if (body != "")
        {
            await TryAsync(() => issues.CreateCommentAsync(issue, body, ct), "failed to post activity comment", issue.Id);
        }
        if (!sync.AutoCloseOnMerge)
        {
            return;
        }
        if (action == "closed" && pr.Merged && closes && sync.DoneStateId is { } done)
        {
            await TryAsync(() => issues.SetStateAsync(issue.Id, done, ct), "failed to close issue", issue.Id);
        }
        else if ((action is "opened" or "reopened" or "ready_for_review") && sync.InProgressStateId is { } prog)
        {
            await TryAsync(() => issues.SetStateAsync(issue.Id, prog, ct), "failed to mark in-progress", issue.Id);
        }
    }

    /// <summary>Chạy một tác vụ, chỉ ghi log cảnh báo nếu thất bại.</summary>
    private async Task TryAsync(Func<Task> f, string what, Guid issueId)
    {
        try
        {
            await f();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning("github sync: {What} issue_id={Issue} error={Error}", what, issueId, ex.Message);
        }
    }

    /// <summary>Mã hoá chuỗi để chèn an toàn vào HTML.</summary>
    private static string H(string? s) => WebUtility.HtmlEncode(s ?? "");

    /// <summary>Tạo nội dung bình luận mô tả hành động trên pull request.</summary>
    private static string FormatPrComment(GhPullRequest pr, string action)
    {
        string verb;
        if (action == "opened" && pr.Draft)
        {
            verb = "opened a draft pull request";
        }
        else if (action == "opened")
        {
            verb = "opened pull request";
        }
        else if (action == "ready_for_review")
        {
            verb = "marked pull request ready for review";
        }
        else if (action == "converted_to_draft")
        {
            verb = "converted pull request to draft";
        }
        else if (action == "reopened")
        {
            verb = "reopened pull request";
        }
        else if (action == "closed" && pr.Merged)
        {
            verb = "merged pull request";
        }
        else if (action == "closed")
        {
            verb = "closed pull request";
        }
        else
        {
            return ""; // edited and anything else: noisy
        }
        var author = pr.User.Login == "" ? "Someone" : pr.User.Login;
        return $"<p><strong>@{H(author)}</strong> {H(verb)} <a href=\"{H(pr.HtmlUrl.Trim())}\" target=\"_blank\" rel=\"noopener noreferrer\">#{pr.Number} {H(pr.Title)}</a></p>";
    }

    /// <summary>Xác định mã issue được phát hiện từ tiêu đề, nội dung hay tên nhánh của pull request.</summary>
    private static string DetectionSource(GhPullRequest pr, IssueRef r)
    {
        var id = r.ToString();
        if (pr.Title.ToUpperInvariant().Contains(id))
        {
            return "title";
        }
        if ((pr.Body ?? "").ToUpperInvariant().Contains(id))
        {
            return "body";
        }
        if (pr.Head.Ref.ToUpperInvariant().Contains(id))
        {
            return "branch";
        }
        return "unknown";
    }

    /// <summary>Xử lý sự kiện push: liên kết issue được nhắc trong commit và nhánh.</summary>
    private async Task HandlePushAsync(byte[] payload, CancellationToken ct)
    {
        var e = JsonSerializer.Deserialize<GhPushEvent>(payload) ?? new();
        if (e.Installation is null || e.Deleted)
        {
            return;
        }
        var syncs = await SyncsForRepoAsync(e.Installation.Id, e.Repository.Id, ct);
        if (syncs.Count == 0)
        {
            return;
        }
        var branch = e.Ref.StartsWith("refs/heads/", StringComparison.Ordinal) ? e.Ref["refs/heads/".Length..] : e.Ref;
        var commitRefs = new List<IssueRef>();
        foreach (var c in e.Commits)
        {
            commitRefs = RefParse.MergeRefs(commitRefs, RefParse.ExtractRefs(c.Message));
        }
        var all = RefParse.MergeRefs(RefParse.ExtractRefsFromBranch(branch), commitRefs);
        if (all.Count == 0)
        {
            return;
        }
        var n = e.Commits.Count;
        if (n == 0 || e.Created)
        {
            return;
        }
        var author = e.Sender.Login == "" ? "Someone" : e.Sender.Login;
        var body = $"<p><strong>@{H(author)}</strong> pushed {n} commit{(n != 1 ? "s" : "")} to <code>{H(branch)}</code>.</p>";
        foreach (var sync in syncs)
        {
            foreach (var r in all)
            {
                var p = await projects.GetByWorkspaceAndIdentifierAsync(sync.WorkspaceId, r.Identifier, ct);
                if (p is null || p.Id != sync.ProjectId)
                {
                    continue;
                }
                var issue = await issues.GetByProjectAndSequenceAsync(p.Id, r.Number, ct);
                if (issue is null)
                {
                    continue;
                }
                await TryAsync(() => issues.CreateCommentAsync(issue, body, ct), "failed to post push comment", issue.Id);
            }
        }
    }

    /// <summary>Xử lý bình luận mới trên pull request để liên kết các issue được nhắc.</summary>
    private async Task HandleIssueCommentAsync(byte[] payload, string action, CancellationToken ct)
    {
        if (action != "created")
        {
            return;
        }
        var e = JsonSerializer.Deserialize<GhIssueCommentEvent>(payload) ?? new();
        if (e.Installation is null || !e.Issue.IsPullRequest)
        {
            return; // only PR comments are mirrored
        }
        var syncs = await SyncsForRepoAsync(e.Installation.Id, e.Repository.Id, ct);
        foreach (var sync in syncs)
        {
            var links = await github.ListLinksByPrAsync(sync.Id, e.Issue.Number, "pull_request", ct);
            if (links.Count == 0)
            {
                continue;
            }
            var author = e.Comment.User.Login == "" ? "Someone" : e.Comment.User.Login;
            var excerpt = e.Comment.Body;
            if (excerpt.Length > 280)
            {
                excerpt = excerpt[..280] + "…";
            }
            excerpt = excerpt.Replace("\n", " ");
            var body = $"<p>\U0001F4AC <strong>@{H(author)}</strong> commented on <a href=\"{H(e.Comment.HtmlUrl.Trim())}\" target=\"_blank\" rel=\"noopener noreferrer\">#{e.Issue.Number}</a>: {H(excerpt)}</p>";
            foreach (var link in links)
            {
                await TryAsync(() => issues.CreateCommentAsync(new IssueHandle(link.IssueId, link.ProjectId, link.WorkspaceId), body, ct), "failed to mirror PR comment", link.IssueId);
            }
        }
    }
}
