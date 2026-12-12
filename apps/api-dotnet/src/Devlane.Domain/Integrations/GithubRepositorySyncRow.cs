using Devlane.Domain.Common;

namespace Devlane.Domain.Integrations;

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

    /// <summary>Chuyển cấu hình đồng bộ repository thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["repository_id"] = RepositoryId,
            ["actor_id"] = ActorId,
            ["workspace_integration_id"] = WorkspaceIntegrationId,
        };
        IntegrationJson.Put(d, "label_id", LabelId);
        d["project_id"] = ProjectId;
        d["workspace_id"] = WorkspaceId;
        d["auto_link"] = AutoLink;
        d["auto_close_on_merge"] = AutoCloseOnMerge;
        IntegrationJson.Put(d, "in_progress_state_id", InProgressStateId);
        IntegrationJson.Put(d, "done_state_id", DoneStateId);
        d["created_at"] = IntegrationJson.U(CreatedAt);
        d["updated_at"] = IntegrationJson.U(UpdatedAt);
        IntegrationJson.Put(d, "created_by_id", CreatedById);
        IntegrationJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
