using System.Text.Json;
using System.Text.Json.Nodes;

namespace Devlane.Api.Features.Integrations;

internal static class IJ
{
    public static DateTime U(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static DateTime? U(DateTime? d) => d is null ? null : DateTime.SpecifyKind(d.Value, DateTimeKind.Utc);
    public static void Put(Dictionary<string, object?> d, string k, string? v) { if (!string.IsNullOrEmpty(v)) d[k] = v; }
    public static void Put(Dictionary<string, object?> d, string k, Guid? v) { if (v is not null) d[k] = v; }

    /// <summary>Parses a JSON object column. Null/blank/non-object yields null.</summary>
    public static JsonObject? Obj(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        try { return JsonNode.Parse(s) as JsonObject; } catch (JsonException) { return null; }
    }

    /// <summary>Go omitempty on a map: drop when nil or empty.</summary>
    public static void PutObj(Dictionary<string, object?> d, string k, JsonObject? o) { if (o is { Count: > 0 }) d[k] = o; }
}

public sealed class IntegrationRow
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Provider { get; set; } = "";
    public int Network { get; set; }
    public string? Description { get; set; }
    public string? Author { get; set; }
    public string? WebhookUrl { get; set; }
    public string? RedirectUrl { get; set; }
    public string? Metadata { get; set; }
    public bool Verified { get; set; }
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["title"] = Title, ["provider"] = Provider, ["network"] = Network };
        IJ.PutObj(d, "description", IJ.Obj(Description));
        IJ.Put(d, "author", Author);
        IJ.Put(d, "webhook_url", WebhookUrl);
        IJ.Put(d, "redirect_url", RedirectUrl);
        IJ.PutObj(d, "metadata", IJ.Obj(Metadata));
        d["verified"] = Verified;
        IJ.Put(d, "avatar_url", AvatarUrl);
        d["created_at"] = IJ.U(CreatedAt); d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById); IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class WorkspaceIntegrationRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ActorId { get; set; }
    public Guid IntegrationId { get; set; }
    public Guid? ApiTokenId { get; set; }
    public string? Metadata { get; set; }
    public string? Config { get; set; }
    public long? InstallationId { get; set; }
    public string? AccountLogin { get; set; }
    public string? AccountType { get; set; }
    public string? AccountAvatarUrl { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
    public string? Provider { get; set; }

    /// <summary>Go json shape. Secrets inside config (the encrypted Slack bot token) are never returned.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["workspace_id"] = WorkspaceId, ["actor_id"] = ActorId, ["integration_id"] = IntegrationId };
        IJ.Put(d, "api_token_id", ApiTokenId);
        IJ.PutObj(d, "metadata", IJ.Obj(Metadata));
        var cfg = IJ.Obj(Config);
        if (cfg is not null) { cfg.Remove("bot_token"); IJ.PutObj(d, "config", cfg); }
        if (InstallationId is not null) d["installation_id"] = InstallationId;
        IJ.Put(d, "account_login", AccountLogin);
        IJ.Put(d, "account_type", AccountType);
        IJ.Put(d, "account_avatar_url", AccountAvatarUrl);
        if (SuspendedAt is not null) d["suspended_at"] = IJ.U(SuspendedAt);
        d["created_at"] = IJ.U(CreatedAt); d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById); IJ.Put(d, "updated_by_id", UpdatedById);
        IJ.Put(d, "provider", Provider);
        return d;
    }
}

public sealed class GithubRepositoryRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Url { get; set; }
    public string? Config { get; set; }
    public long RepositoryId { get; set; }
    public string Owner { get; set; } = "";
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["name"] = Name };
        IJ.Put(d, "url", Url);
        IJ.PutObj(d, "config", IJ.Obj(Config));
        d["repository_id"] = RepositoryId; d["owner"] = Owner; d["project_id"] = ProjectId; d["workspace_id"] = WorkspaceId;
        d["created_at"] = IJ.U(CreatedAt); d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById); IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class GithubRepositorySyncRow
{
    public Guid Id { get; set; }
    public Guid RepositoryId { get; set; }
    public Guid ActorId { get; set; }
    public Guid WorkspaceIntegrationId { get; set; }
    public Guid? LabelId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public bool AutoLink { get; set; }
    public bool AutoCloseOnMerge { get; set; }
    public Guid? InProgressStateId { get; set; }
    public Guid? DoneStateId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["repository_id"] = RepositoryId, ["actor_id"] = ActorId, ["workspace_integration_id"] = WorkspaceIntegrationId,
        };
        IJ.Put(d, "label_id", LabelId);
        d["project_id"] = ProjectId; d["workspace_id"] = WorkspaceId; d["auto_link"] = AutoLink; d["auto_close_on_merge"] = AutoCloseOnMerge;
        IJ.Put(d, "in_progress_state_id", InProgressStateId); IJ.Put(d, "done_state_id", DoneStateId);
        d["created_at"] = IJ.U(CreatedAt); d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById); IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class GithubIssueSyncRow
{
    public Guid Id { get; set; }
    public long RepoIssueId { get; set; }
    public long GithubIssueId { get; set; }
    public string IssueUrl { get; set; } = "";
    public Guid IssueId { get; set; }
    public Guid RepositorySyncId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Kind { get; set; } = "pull_request";
    public string State { get; set; } = "open";
    public string? Title { get; set; }
    public bool Draft { get; set; }
    public DateTime? MergedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? AuthorLogin { get; set; }
    public string? BaseBranch { get; set; }
    public string? HeadBranch { get; set; }
    public string? DetectionSource { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["repo_issue_id"] = RepoIssueId, ["github_issue_id"] = GithubIssueId, ["issue_url"] = IssueUrl, ["issue_id"] = IssueId,
            ["repository_sync_id"] = RepositorySyncId, ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId, ["kind"] = Kind, ["state"] = State,
        };
        IJ.Put(d, "title", Title);
        d["draft"] = Draft;
        if (MergedAt is not null) d["merged_at"] = IJ.U(MergedAt);
        if (ClosedAt is not null) d["closed_at"] = IJ.U(ClosedAt);
        IJ.Put(d, "author_login", AuthorLogin); IJ.Put(d, "base_branch", BaseBranch); IJ.Put(d, "head_branch", HeadBranch);
        IJ.Put(d, "detection_source", DetectionSource);
        d["created_at"] = IJ.U(CreatedAt); d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById); IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class SlackChannelLinkRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceIntegrationId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string? ChannelId { get; set; }
    public string? ChannelName { get; set; }
    public string? Events { get; set; }
    public Guid ActorId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["workspace_integration_id"] = WorkspaceIntegrationId, ["project_id"] = ProjectId, ["workspace_id"] = WorkspaceId,
            ["channel_id"] = ChannelId ?? "", ["channel_name"] = ChannelName ?? "", ["events"] = (object?)IJ.Obj(Events) ?? new JsonObject(),
            ["actor_id"] = ActorId, ["created_at"] = IJ.U(CreatedAt), ["updated_at"] = IJ.U(UpdatedAt),
        };
        IJ.Put(d, "created_by_id", CreatedById); IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class ImporterRow
{
    public Guid Id { get; set; }
    public string Service { get; set; } = "";
    public string Status { get; set; } = "queued";
    public string? Metadata { get; set; }
    public string? Config { get; set; }
    public string? Data { get; set; }
    public int TotalCount { get; set; }
    public int ProcessedCount { get; set; }
    public int ErrorCount { get; set; }
    public string? ErrorMessage { get; set; }
    public string? SourceFilename { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid InitiatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id, ["service"] = Service, ["status"] = Status };
        IJ.PutObj(d, "metadata", IJ.Obj(Metadata));
        IJ.PutObj(d, "config", IJ.Obj(Config));
        d["total_count"] = TotalCount; d["processed_count"] = ProcessedCount; d["error_count"] = ErrorCount;
        IJ.Put(d, "error_message", ErrorMessage);
        IJ.Put(d, "source_filename", SourceFilename);
        IJ.Put(d, "project_id", ProjectId);
        d["workspace_id"] = WorkspaceId; d["initiated_by_id"] = InitiatedById;
        d["created_at"] = IJ.U(CreatedAt); d["updated_at"] = IJ.U(UpdatedAt);
        IJ.Put(d, "created_by_id", CreatedById); IJ.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}

public sealed class ExporterRow
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string Type { get; set; } = "issue_exports";
    public string Provider { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Reason { get; set; }
    public string? Filters { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid InitiatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>();
        d["id"] = Id;
        IJ.Put(d, "name", Name);
        d["type"] = Type; d["provider"] = Provider; d["status"] = Status;
        IJ.Put(d, "reason", Reason);
        IJ.PutObj(d, "filters", IJ.Obj(Filters));
        d["created_at"] = IJ.U(CreatedAt); d["updated_at"] = IJ.U(UpdatedAt);
        d["workspace_id"] = WorkspaceId; d["initiated_by_id"] = InitiatedById;
        return d;
    }
}
