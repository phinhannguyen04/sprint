using Devlane.Domain.Common;

namespace Devlane.Domain.Projects;

public sealed class ProjectInvite
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Email { get; set; } = "";
    public bool Accepted { get; set; }
    public string Token { get; set; } = "";
    public string? Message { get; set; }
    public DateTime? RespondedAt { get; set; }
    public short Role { get; set; } = 10;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển lời mời project thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["email"] = Email,
            ["accepted"] = Accepted,
            ["token"] = Token,
        };
        ProjectJson.Put(d, "message", Message);
        if (RespondedAt is not null)
        {
            d["responded_at"] = ProjectJson.U(RespondedAt.Value);
        }
        d["role"] = Role;
        d["created_at"] = ProjectJson.U(CreatedAt);
        d["updated_at"] = ProjectJson.U(UpdatedAt);
        ProjectJson.Put(d, "created_by_id", CreatedById);
        ProjectJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
