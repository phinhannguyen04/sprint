using Devlane.Domain.Common;

namespace Devlane.Domain.CyclesModules;

public sealed class ModuleLink
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public Guid ModuleId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    /// <summary>Chuyển liên kết module thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["title"] = Title,
            ["url"] = Url,
            ["module_id"] = ModuleId,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["created_at"] = ProjectJson.U(CreatedAt),
            ["updated_at"] = ProjectJson.U(UpdatedAt),
        };
        ProjectJson.Put(d, "created_by_id", CreatedById);
        ProjectJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
