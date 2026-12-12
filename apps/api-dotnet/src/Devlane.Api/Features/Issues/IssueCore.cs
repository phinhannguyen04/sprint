using System.Text.RegularExpressions;

namespace Devlane.Api.Features.Issues;

public enum IssueError
{
    /// <summary>Workspace/project access failed (Go ErrProjectForbidden / ErrProjectNotFound).</summary>
    Denied,
    IssueNotFound, CommentNotFound, AttachmentNotFound, PageNotFound,
    InvalidState, InvalidLabel, InvalidParent, InvalidAssignee, InvalidPriority,
    EpicHasChildren, MoveSameProject, ReactionExists, StorageNotConfigured,
    /// <summary>Workspace access failed (Go ErrWorkspaceNotFound / ErrWorkspaceForbidden).</summary>
    WorkspaceDenied,
}

public sealed class IssueException(IssueError code) : Exception(Msg(code))
{
    public IssueError Code { get; } = code;

    private static string Msg(IssueError c) => c switch
    {
        IssueError.InvalidState => "invalid state for project",
        IssueError.InvalidLabel => "invalid label for project",
        IssueError.InvalidParent => "invalid parent for project",
        IssueError.InvalidAssignee => "assignee is not a workspace member",
        IssueError.InvalidPriority => "invalid priority",
        IssueError.IssueNotFound => "issue not found",
        IssueError.CommentNotFound => "comment not found",
        IssueError.AttachmentNotFound => "attachment not found",
        IssueError.ReactionExists => "reaction already exists",
        _ => c.ToString(),
    };
}

/// <summary>
/// Optional fan-out hooks for other features (notifications, webhooks, realtime). Register any number of implementations
/// (services.AddSingleton&lt;IIssueEvents, MyImpl&gt;()); all methods default to no-ops and failures are swallowed so they never fail the
/// user's action (same best-effort semantics as the Go notification/webhook services).
/// </summary>
public interface IIssueEvents
{
    Task IssueCreatedAsync(Issue issue, Guid actor, CancellationToken ct) => Task.CompletedTask;
    Task IssueFieldChangedAsync(Issue issue, Guid actor, string field, string oldValue, string newValue, CancellationToken ct) => Task.CompletedTask;
    Task IssueStateChangedAsync(Issue issue, Guid actor, Guid? prevState, Guid? newState, CancellationToken ct) => Task.CompletedTask;
    Task IssueAssignedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> assignees, CancellationToken ct) => Task.CompletedTask;
    Task IssueMentionedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> mentioned, string where, CancellationToken ct) => Task.CompletedTask;
    Task IssueCommentedAsync(Issue issue, Guid actor, string comment, IReadOnlyList<Guid> mentioned, CancellationToken ct) => Task.CompletedTask;
    Task IssueDeletedAsync(Guid issueId, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Planning poker round started: receivers are the project members asked to estimate.</summary>
    Task IssuePokerStartedAsync(Issue issue, Guid actor, IReadOnlyList<Guid> receivers, CancellationToken ct) => Task.CompletedTask;
    /// <summary>Webhook event "issue" with action created|updated|deleted (not raised for drafts).</summary>
    Task IssueWebhookAsync(Issue issue, string action, CancellationToken ct) => Task.CompletedTask;
}

internal static partial class Mentions
{
    [GeneratedRegex(@"<span\b[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex SpanRx();
    [GeneratedRegex("""data-type\s*=\s*(?:"([^"]*)"|'([^']*)')""", RegexOptions.IgnoreCase)] private static partial Regex TypeRx();
    [GeneratedRegex("""data-id\s*=\s*(?:"([^"]*)"|'([^']*)')""", RegexOptions.IgnoreCase)] private static partial Regex IdRx();

    /// <summary>Port of text.ParseMentionUserIDs: deduplicated user ids from &lt;span data-type="mention" data-id="UUID"&gt;.</summary>
    public static List<Guid> Parse(string? html)
    {
        var res = new List<Guid>();
        if (string.IsNullOrWhiteSpace(html)) return res;
        foreach (Match m in SpanRx().Matches(html))
        {
            var t = TypeRx().Match(m.Value);
            var i = IdRx().Match(m.Value);
            if (!t.Success || !i.Success) continue;
            if ((t.Groups[1].Success ? t.Groups[1].Value : t.Groups[2].Value) != "mention") continue;
            var raw = i.Groups[1].Success ? i.Groups[1].Value : i.Groups[2].Value;
            if (Guid.TryParse(raw, out var g) && g != Guid.Empty && !res.Contains(g)) res.Add(g);
        }
        return res;
    }
}

internal static class IJ
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static void Put(Dictionary<string, object?> d, string key, string? v) { if (!string.IsNullOrEmpty(v)) d[key] = v; }
    public static void Put(Dictionary<string, object?> d, string key, Guid? v) { if (v is not null) d[key] = v; }
    public static void PutTime(Dictionary<string, object?> d, string key, DateTime? v) { if (v is not null) d[key] = U(v.Value); }
    public static string? S(Guid? g) => g?.ToString();
    public static string DateStr(DateTime? d) => d is null ? "" : d.Value.ToString("yyyy-MM-dd");
    public static string GuidStr(Guid? g) => g is null || g == Guid.Empty ? "" : g.Value.ToString();
}
