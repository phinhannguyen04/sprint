using Devlane.Domain.Common;

namespace Devlane.Domain.Workspaces;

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

    /// <summary>Chuyển lời mời workspace thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["workspace_id"] = WorkspaceId,
            ["email"] = Email,
            ["accepted"] = Accepted,
            ["token"] = Token,
        };
        if (!string.IsNullOrEmpty(Message))
        {
            d["message"] = Message;
        }
        if (RespondedAt is not null)
        {
            d["responded_at"] = ExtrasJson.Utc(RespondedAt);
        }
        d["role"] = Role;
        d["created_at"] = ExtrasJson.Utc(CreatedAt);
        d["updated_at"] = ExtrasJson.Utc(UpdatedAt);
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
