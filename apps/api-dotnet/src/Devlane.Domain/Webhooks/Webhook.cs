using Devlane.Domain.Common;

namespace Devlane.Domain.Webhooks;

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
            ["id"] = Id,
            ["url"] = Url,
            ["is_active"] = IsActive,
            ["project"] = Project,
            ["issue"] = Issue,
            ["module"] = Module,
            ["cycle"] = Cycle,
            ["issue_comment"] = IssueComment,
            ["is_internal"] = IsInternal,
            ["version"] = Version,
            ["workspace_id"] = WorkspaceId,
            ["created_at"] = ExtrasJson.Utc(CreatedAt),
            ["updated_at"] = ExtrasJson.Utc(UpdatedAt),
        };
        if (CreatedById is not null)
        {
            d["created_by_id"] = CreatedById;
        }
        if (UpdatedById is not null)
        {
            d["updated_by_id"] = UpdatedById;
        }
        return d;
    }
}
