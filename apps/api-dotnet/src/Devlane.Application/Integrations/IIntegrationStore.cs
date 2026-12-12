using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>IntegrationStore</c> in Devlane.Infrastructure.</summary>
public interface IIntegrationStore
{
    /// <summary>Liệt kê các tích hợp được hỗ trợ.</summary>
    Task<IReadOnlyList<IntegrationRow>> ListAsync(CancellationToken ct);

    /// <summary>Lấy tích hợp theo nhà cung cấp.</summary>
    Task<IntegrationRow?> GetByProviderAsync(string provider, CancellationToken ct);

    /// <summary>Lấy tích hợp đã cài của workspace theo id.</summary>
    Task<WorkspaceIntegrationRow?> GetWiByIdAsync(Guid id, CancellationToken ct);

    /// <summary>Lấy tích hợp đã cài theo installation id.</summary>
    Task<WorkspaceIntegrationRow?> GetWiByInstallationAsync(long installationId, CancellationToken ct);

    /// <summary>Lấy tích hợp đã cài của workspace theo nhà cung cấp.</summary>
    Task<WorkspaceIntegrationRow?> GetWiByWorkspaceAndProviderAsync(Guid workspaceId, string provider, CancellationToken ct);

    /// <summary>Liệt kê các tích hợp đã cài của workspace.</summary>
    Task<IReadOnlyList<WorkspaceIntegrationRow>> ListWiByWorkspaceAsync(Guid workspaceId, CancellationToken ct);

    /// <summary>Thêm một tích hợp cho workspace.</summary>
    Task CreateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct);

    /// <summary>Lưu thay đổi của tích hợp đã cài.</summary>
    Task UpdateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct);

    /// <summary>Un-deletes a soft-deleted row so the (workspace_id, integration_id) unique constraint doesn't block a re-install.</summary>
    Task<WorkspaceIntegrationRow?> ReviveWiAsync(Guid workspaceId, Guid integrationId, CancellationToken ct);

    /// <summary>Xoá mềm một tích hợp đã cài.</summary>
    Task DeleteWiAsync(Guid id, CancellationToken ct);

    /// <summary>Đánh dấu tạm ngưng hoặc bỏ tạm ngưng một tích hợp.</summary>
    Task MarkSuspendedAsync(Guid id, bool suspended, CancellationToken ct);
}
