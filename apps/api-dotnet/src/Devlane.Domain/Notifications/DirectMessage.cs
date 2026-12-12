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
}
