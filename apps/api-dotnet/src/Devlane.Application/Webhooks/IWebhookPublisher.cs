namespace Devlane.Application.Webhooks;

/// <summary>Gọi khi một entity thay đổi để phát webhook; không bao giờ ném lỗi.</summary>
public interface IWebhookPublisher
{
    /// <param name="eventName">project | issue | module | cycle | issue_comment (anything else is ignored).</param>
    Task DispatchAsync(Guid workspaceId, string eventName, Dictionary<string, object?> payload, CancellationToken ct = default);
}
