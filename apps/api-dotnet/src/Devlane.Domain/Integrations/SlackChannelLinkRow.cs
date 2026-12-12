using System.Text.Json.Nodes;
using Devlane.Domain.Common;

namespace Devlane.Domain.Integrations;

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

    /// <summary>Chuyển liên kết kênh Slack thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["workspace_integration_id"] = WorkspaceIntegrationId,
            ["project_id"] = ProjectId,
            ["workspace_id"] = WorkspaceId,
            ["channel_id"] = ChannelId ?? "",
            ["channel_name"] = ChannelName ?? "",
            ["events"] = (object?)IntegrationJson.Obj(Events) ?? new JsonObject(),
            ["actor_id"] = ActorId,
            ["created_at"] = IntegrationJson.U(CreatedAt),
            ["updated_at"] = IntegrationJson.U(UpdatedAt),
        };
        IntegrationJson.Put(d, "created_by_id", CreatedById);
        IntegrationJson.Put(d, "updated_by_id", UpdatedById);
        return d;
    }
}
