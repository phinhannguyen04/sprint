using Devlane.Domain.Common;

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

    /// <summary>Chuyển nhật ký webhook thành object JSON để trả về client.</summary>
    public Dictionary<string, object?> ToJson()
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["webhook_id"] = WebhookId,
            ["workspace_id"] = WorkspaceId,
            ["event_type"] = EventType ?? "",
            ["request_method"] = RequestMethod ?? "",
        };
        if (!string.IsNullOrEmpty(RequestHeaders))
        {
            d["request_headers"] = RequestHeaders;
        }
        if (!string.IsNullOrEmpty(RequestBody))
        {
            d["request_body"] = RequestBody;
        }
        d["response_status"] = ResponseStatus ?? "";
        if (!string.IsNullOrEmpty(ResponseHeaders))
        {
            d["response_headers"] = ResponseHeaders;
        }
        if (!string.IsNullOrEmpty(ResponseBody))
        {
            d["response_body"] = ResponseBody;
        }
        d["retry_count"] = RetryCount;
        d["created_at"] = ExtrasJson.Utc(CreatedAt);
        d["updated_at"] = ExtrasJson.Utc(UpdatedAt);
        return d;
    }
}
