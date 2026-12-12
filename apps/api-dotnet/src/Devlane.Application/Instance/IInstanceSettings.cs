using System.Text.Json.Nodes;

namespace Devlane.Application.Instance;

/// <summary>
/// Typed access to instance-level configuration for other features. Inject this instead of touching the stores.
/// Raw values keep secrets encrypted (wire-compatible with Go); use the Decrypted variants for server-side use.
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

    /// <summary>Raised after an admin saves a section (hot reload hook, Go: OnSectionUpdated).</summary>
    event Func<string, Task>? SectionUpdated;
}
