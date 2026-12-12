using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>
/// Sends the "you're invited" email after an invitation is created (Go: queue.PublishSendEmail kind "workspace_invite").
/// The default is a no-op; the mail feature replaces it by registering its own implementation before this feature's
/// TryAdd runs, or via services.Replace.
/// </summary>
public interface IInviteMailer
{
    /// <summary>Gửi email mời vào workspace nếu đã cấu hình địa chỉ ứng dụng.</summary>
    Task SendWorkspaceInviteAsync(WorkspaceInvite invite, Workspace workspace, CancellationToken ct);
}
