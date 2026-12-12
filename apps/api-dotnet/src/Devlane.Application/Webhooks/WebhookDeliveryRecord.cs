namespace Devlane.Application.Webhooks;

public sealed class WebhookDeliveryRecord
{
    public string WebhookId { get; init; } = "";
    public string WorkspaceId { get; init; } = "";
    public string EventType { get; init; } = "";
    public string RequestHeaders { get; init; } = "";
    public string RequestBody { get; init; } = "";
    public string ResponseStatus { get; init; } = "";
    public string ResponseHeaders { get; init; } = "";
    public string ResponseBody { get; init; } = "";
    public int RetryCount { get; init; }
}
