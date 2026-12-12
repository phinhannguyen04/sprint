using System.Text.Json.Nodes;
using Devlane.Domain.Common;

namespace Devlane.Domain.Notifications;

public sealed class Notification
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string? Message { get; set; }          // JSON text
    public string? Sender { get; set; }
    public Guid ReceiverId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? TriggeredById { get; set; }
    public Guid? EntityIdentifier { get; set; }
    public string? EntityName { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? SnoozedTill { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Go JSON shape (omitempty fields dropped when null/empty).</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?> { ["id"] = Id.ToString(), ["title"] = Title };
        if (!string.IsNullOrEmpty(Message))
        {
            try
            {
                d["message"] = JsonNode.Parse(Message);
            }
            catch { /* skip malformed */ }
        }
        if (!string.IsNullOrEmpty(Sender))
        {
            d["sender"] = Sender;
        }
        d["receiver_id"] = ReceiverId.ToString();
        d["workspace_id"] = WorkspaceId.ToString();
        if (ProjectId is not null)
        {
            d["project_id"] = ProjectId.Value.ToString();
        }
        if (TriggeredById is not null)
        {
            d["triggered_by_id"] = TriggeredById.Value.ToString();
        }
        if (EntityIdentifier is not null)
        {
            d["entity_identifier"] = EntityIdentifier.Value.ToString();
        }
        if (!string.IsNullOrEmpty(EntityName))
        {
            d["entity_name"] = EntityName;
        }
        if (ReadAt is not null)
        {
            d["read_at"] = UtcTime.Of(ReadAt);
        }
        if (SnoozedTill is not null)
        {
            d["snoozed_till"] = UtcTime.Of(SnoozedTill);
        }
        if (ArchivedAt is not null)
        {
            d["archived_at"] = UtcTime.Of(ArchivedAt);
        }
        d["created_at"] = UtcTime.Of(CreatedAt);
        d["updated_at"] = UtcTime.Of(UpdatedAt);
        return d;
    }
}
