namespace Devlane.Application.Messaging;

/// <summary>Queue names and task types (port of Go internal/queue/queue.go).</summary>
public static class Queues
{
    public const string Emails = "devlane.emails";
    public const string Webhooks = "devlane.webhooks";
    public const string Imports = "devlane.imports";
    public const string Slack = "devlane.slack";
    public const string Default = "devlane.default";
    public static readonly string[] All = [Emails, Webhooks, Imports, Slack, Default];

    public const string TaskSendEmail = "send_email";
    public const string TaskWebhookDeliver = "webhook_deliver";
    public const string TaskSlackPost = "slack_post";
    public const string TaskImportRun = "import_run";
}
