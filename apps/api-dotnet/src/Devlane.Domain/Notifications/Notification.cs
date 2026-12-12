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
}
