using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>IntegrationStore</c> in Devlane.Infrastructure.</summary>
public interface IIntegrationStore
{
    Task<IReadOnlyList<IntegrationRow>> ListAsync(CancellationToken ct);

    Task<IntegrationRow?> GetByProviderAsync(string provider, CancellationToken ct);

    Task<WorkspaceIntegrationRow?> GetWiByIdAsync(Guid id, CancellationToken ct);

    Task<WorkspaceIntegrationRow?> GetWiByInstallationAsync(long installationId, CancellationToken ct);

    Task<WorkspaceIntegrationRow?> GetWiByWorkspaceAndProviderAsync(Guid workspaceId, string provider, CancellationToken ct);

    Task<IReadOnlyList<WorkspaceIntegrationRow>> ListWiByWorkspaceAsync(Guid workspaceId, CancellationToken ct);

    Task CreateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct);

    Task UpdateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct);

    /// <summary>Un-deletes a soft-deleted row so the (workspace_id, integration_id) unique constraint doesn't block a re-install.</summary>
    Task<WorkspaceIntegrationRow?> ReviveWiAsync(Guid workspaceId, Guid integrationId, CancellationToken ct);

    Task DeleteWiAsync(Guid id, CancellationToken ct);

    Task MarkSuspendedAsync(Guid id, bool suspended, CancellationToken ct);
}
