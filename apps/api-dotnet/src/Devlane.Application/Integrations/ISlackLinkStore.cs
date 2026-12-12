using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>SlackLinkStore</c> in Devlane.Infrastructure.</summary>
public interface ISlackLinkStore
{
    /// <summary>Lấy kênh Slack đã liên kết với project.</summary>
    Task<SlackChannelLinkRow?> GetByProjectAsync(Guid projectId, CancellationToken ct);

    /// <summary>Xoá mềm liên kết kênh Slack của project.</summary>
    Task SoftDeleteAsync(Guid projectId, CancellationToken ct);

    /// <summary>Thêm liên kết giữa project và kênh Slack.</summary>
    Task<SlackChannelLinkRow> CreateAsync(SlackChannelLinkRow l, CancellationToken ct);

    /// <summary>Cập nhật danh sách sự kiện được gửi tới kênh Slack.</summary>
    Task UpdateEventsAsync(Guid id, string eventsJson, Guid actorId, CancellationToken ct);
}
