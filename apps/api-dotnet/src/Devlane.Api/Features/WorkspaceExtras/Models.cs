namespace Devlane.Api.Features.WorkspaceExtras;

public sealed class ApiToken
{
    public Guid Id { get; set; }
    public string Label { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastUsed { get; set; }
    public Guid UserId { get; set; }
    public Guid? WorkspaceId { get; set; }
    public DateTime? ExpiredAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class MemberRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid MemberId { get; set; }
    public short Role { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Dictionary<string, object?> ToJson() => new()
    {
        ["id"] = Id, ["workspace_id"] = WorkspaceId, ["member_id"] = MemberId, ["role"] = Role,
        ["created_at"] = Json.Utc(CreatedAt), ["updated_at"] = Json.Utc(UpdatedAt),
    };
}

public sealed class WorkspaceInvite
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Email { get; set; } = "";
    public bool Accepted { get; set; }
    public string Token { get; set; } = "";
    public string? Message { get; set; }
    public DateTime? RespondedAt { get; set; }
    public short Role { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["workspace_id"] = WorkspaceId, ["email"] = Email, ["accepted"] = Accepted, ["token"] = Token,
        };
        if (!string.IsNullOrEmpty(Message)) d["message"] = Message;
        if (RespondedAt is not null) d["responded_at"] = Json.Utc(RespondedAt);
        d["role"] = Role; d["created_at"] = Json.Utc(CreatedAt); d["updated_at"] = Json.Utc(UpdatedAt);
        if (CreatedById is not null) d["created_by_id"] = CreatedById;
        if (UpdatedById is not null) d["updated_by_id"] = UpdatedById;
        return d;
    }
}

public sealed class Webhook
{
    public Guid Id { get; set; }
    public string Url { get; set; } = "";
    public string? SecretKey { get; set; }
    public bool IsActive { get; set; }
    public bool Project { get; set; }
    public bool Issue { get; set; }
    public bool Module { get; set; }
    public bool Cycle { get; set; }
    public bool IssueComment { get; set; }
    public bool IsInternal { get; set; }
    public string Version { get; set; } = "v1";
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Go json shape (secret_key is never included).</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["url"] = Url, ["is_active"] = IsActive, ["project"] = Project, ["issue"] = Issue, ["module"] = Module,
            ["cycle"] = Cycle, ["issue_comment"] = IssueComment, ["is_internal"] = IsInternal, ["version"] = Version,
            ["workspace_id"] = WorkspaceId, ["created_at"] = Json.Utc(CreatedAt), ["updated_at"] = Json.Utc(UpdatedAt),
        };
        if (CreatedById is not null) d["created_by_id"] = CreatedById;
        if (UpdatedById is not null) d["updated_by_id"] = UpdatedById;
        return d;
    }
}

public sealed class WebhookLog
{
    public Guid Id { get; set; }
    public Guid WebhookId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string? EventType { get; set; }
    public string? RequestMethod { get; set; }
    public string? RequestHeaders { get; set; }
    public string? RequestBody { get; set; }
    public string? ResponseStatus { get; set; }
    public string? ResponseHeaders { get; set; }
    public string? ResponseBody { get; set; }
    public int RetryCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id, ["webhook_id"] = WebhookId, ["workspace_id"] = WorkspaceId,
            ["event_type"] = EventType ?? "", ["request_method"] = RequestMethod ?? "",
        };
        if (!string.IsNullOrEmpty(RequestHeaders)) d["request_headers"] = RequestHeaders;
        if (!string.IsNullOrEmpty(RequestBody)) d["request_body"] = RequestBody;
        d["response_status"] = ResponseStatus ?? "";
        if (!string.IsNullOrEmpty(ResponseHeaders)) d["response_headers"] = ResponseHeaders;
        if (!string.IsNullOrEmpty(ResponseBody)) d["response_body"] = ResponseBody;
        d["retry_count"] = RetryCount; d["created_at"] = Json.Utc(CreatedAt); d["updated_at"] = Json.Utc(UpdatedAt);
        return d;
    }
}

internal static class Json
{
    /// <summary>Oracle returns Kind=Unspecified; tag as UTC so output matches Go (RFC3339 with Z).</summary>
    public static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    public static DateTime? Utc(DateTime? d) => d is null ? null : DateTime.SpecifyKind(d.Value, DateTimeKind.Utc);
}
