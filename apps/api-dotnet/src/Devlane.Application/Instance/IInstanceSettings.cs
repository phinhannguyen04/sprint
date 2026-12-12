using System.Text.Json.Nodes;

namespace Devlane.Application.Instance;

/// <summary>
/// Đọc cấu hình cấp instance cho các tính năng khác, thay vì dùng store trực tiếp.
/// Giá trị thô giữ bí mật ở dạng mã hoá; phía server dùng các hàm Decrypted.
/// </summary>
public interface IInstanceSettings
{
    /// <summary>Raw section (e.g. "general", "email", "oauth"); null if the row does not exist. Secrets stay encrypted.</summary>
    Task<JsonObject?> GetAsync(string key, CancellationToken ct = default);

    /// <summary>Section with secret fields decrypted (a secret that cannot be decrypted becomes ""), or defaults when missing.</summary>
    Task<JsonObject> GetDecryptedAsync(string key, CancellationToken ct = default);

    /// <summary>True when the user has an active instance_admins row with role &gt;= Admin.</summary>
    Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default);

    /// <summary>general.only_admin_can_create_workspace (false when unset).</summary>
    Task<bool> OnlyAdminCanCreateWorkspaceAsync(CancellationToken ct = default);

    /// <summary>True when the email section has a non-empty SMTP host.</summary>
    Task<bool> IsSmtpConfiguredAsync(CancellationToken ct = default);

    /// <summary>Phát ra sau khi quản trị viên lưu một mục cấu hình, để nạp lại ngay.</summary>
    event Func<string, Task>? SectionUpdated;
}
