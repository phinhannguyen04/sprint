namespace Devlane.Application.Webhooks;

public sealed class WebhookTarget
{
    public string Id { get; set; } = "";
    public string Url { get; set; } = "";
    public string? SecretKey { get; set; }
}
