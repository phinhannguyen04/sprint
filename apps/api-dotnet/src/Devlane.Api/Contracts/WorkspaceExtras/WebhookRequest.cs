using Devlane.Application.WorkspaceExtras;

namespace Devlane.Api.Contracts.WorkspaceExtras;

/// <summary>Body tạo hoặc sửa webhook.</summary>
public sealed record WebhookRequest(string? Url, bool? IsActive, bool? Project, bool? Issue, bool? Module, bool? Cycle, bool? IssueComment)
{
    /// <summary>Chuyển body webhook thành đầu vào của service.</summary>
    public WebhookInput ToInput() => new(Url, IsActive, Project, Issue, Module, Cycle, IssueComment);
}
