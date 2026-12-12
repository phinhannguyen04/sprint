namespace Devlane.Domain.Webhooks;

public sealed class WebhookLog
{
    public Guid Id { get; set; }
    public Guid WebhookId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string? EventType { get; set; }
    public string? RequestMethod { get; set; }
    public string? RequestHeaders { get; set; }
    public string? RequestBody { get; set; }
    public string? ResponseStatus { get; set; }
    public string? ResponseHeaders { get; set; }
    public string? ResponseBody { get; set; }
    public int RetryCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
