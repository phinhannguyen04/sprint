using Devlane.Domain.Common;

namespace Devlane.Domain.Notifications;

public sealed class DirectMessage
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid SenderId { get; set; }
    public Guid ReceiverId { get; set; }
    public string Body { get; set; } = "";
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Chuyển tin nhắn thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id.ToString(),
            ["workspace_id"] = WorkspaceId.ToString(),
            ["sender_id"] = SenderId.ToString(),
            ["receiver_id"] = ReceiverId.ToString(),
            ["body"] = Body,
        };
        if (ReadAt is not null)
        {
            d["read_at"] = UtcTime.Of(ReadAt);
        }
        d["created_at"] = UtcTime.Of(CreatedAt);
        d["updated_at"] = UtcTime.Of(UpdatedAt);
        return d;
    }
}
