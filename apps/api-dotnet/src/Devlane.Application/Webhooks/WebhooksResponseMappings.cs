using Devlane.Application.Common;
using Devlane.Domain.Webhooks;

namespace Devlane.Application.Webhooks;

/// <summary>Chuyển entity của Webhooks thành dữ liệu trả về.</summary>
public static class WebhooksResponseMappings
{
    /// <summary>Dữ liệu trả về của webhook (không kèm khoá ký).</summary>
    public static WebhookResponse ToResponse(this Webhook e) => new()
    {
        Id = e.Id,
        Url = e.Url,
        IsActive = e.IsActive,
        Project = e.Project,
        Issue = e.Issue,
        Module = e.Module,
        Cycle = e.Cycle,
        IssueComment = e.IssueComment,
        IsInternal = e.IsInternal,
        Version = e.Version,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của lần gửi webhook.</summary>
    public static WebhookLogResponse ToResponse(this WebhookLog e) => new()
    {
        Id = e.Id,
        WebhookId = e.WebhookId,
        WorkspaceId = e.WorkspaceId,
        EventType = e.EventType ?? "",
        RequestMethod = e.RequestMethod ?? "",
        RequestHeaders = ResponseValues.Text(e.RequestHeaders),
        RequestBody = ResponseValues.Text(e.RequestBody),
        ResponseStatus = e.ResponseStatus ?? "",
        ResponseHeaders = ResponseValues.Text(e.ResponseHeaders),
        ResponseBody = ResponseValues.Text(e.ResponseBody),
        RetryCount = e.RetryCount,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
    };
}
