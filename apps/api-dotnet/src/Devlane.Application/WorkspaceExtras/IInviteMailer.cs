using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>
/// Gửi email mời sau khi tạo lời mời. Mặc định không làm gì; tính năng email thay bằng bản của mình
/// bằng cách đăng ký trước hoặc qua services.Replace.
/// </summary>
public interface IInviteMailer
{
    /// <summary>Gửi email mời vào workspace nếu đã cấu hình địa chỉ ứng dụng.</summary>
    Task SendWorkspaceInviteAsync(WorkspaceInvite invite, Workspace workspace, CancellationToken ct);
}
