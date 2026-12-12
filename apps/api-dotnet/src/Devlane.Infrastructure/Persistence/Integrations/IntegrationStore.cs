using Dapper;
using Devlane.Application.Common;
using Devlane.Application.Integrations;
using Devlane.Domain.Integrations;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Integrations;

/// <summary>Truy cập dữ liệu tích hợp và tích hợp đã cài trong workspace.</summary>
public sealed class IntegrationStore(IDbConnectionFactory db) : IIntegrationStore
{
    private const string Cols = "id, title, provider, network, description, author, webhook_url, redirect_url, metadata, verified, avatar_url, created_at, updated_at, created_by_id, updated_by_id";
    private const string WiCols = @"wi.id, wi.workspace_id, wi.actor_id, wi.integration_id, wi.api_token_id, wi.metadata, wi.config, wi.installation_id,
        wi.account_login, wi.account_type, wi.account_avatar_url, wi.suspended_at, wi.created_at, wi.updated_at, wi.created_by_id, wi.updated_by_id,
        i.provider AS provider";
    private const string WiFrom = "FROM workspace_integrations wi INNER JOIN integrations i ON i.id = wi.integration_id";

    /// <summary>Thay chuỗi JSON rỗng bằng object rỗng.</summary>
    private static string J(string? s) => string.IsNullOrWhiteSpace(s) ? "{}" : s;

    /// <inheritdoc />
    public async Task<IReadOnlyList<IntegrationRow>> ListAsync(CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<IntegrationRow>($"SELECT {Cols} FROM integrations ORDER BY title ASC")).AsList();
    }

    /// <inheritdoc />
    public async Task<IntegrationRow?> GetByProviderAsync(string provider, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<IntegrationRow>($"SELECT {Cols} FROM integrations WHERE provider = :p_provider", new { p_provider = provider });
    }

    /// <inheritdoc />
    public async Task<WorkspaceIntegrationRow?> GetWiByIdAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.id = :p_id AND wi.deleted_at IS NULL", new { p_id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<WorkspaceIntegrationRow?> GetWiByInstallationAsync(long installationId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.installation_id = :p_inst AND wi.deleted_at IS NULL", new { p_inst = installationId });
    }

    /// <inheritdoc />
    public async Task<WorkspaceIntegrationRow?> GetWiByWorkspaceAndProviderAsync(Guid workspaceId, string provider, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.workspace_id = :p_ws AND i.provider = :p_provider AND wi.deleted_at IS NULL",
            new { p_ws = workspaceId.ToString(), p_provider = provider });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkspaceIntegrationRow>> ListWiByWorkspaceAsync(Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<WorkspaceIntegrationRow>(
            $"SELECT {WiCols} {WiFrom} WHERE wi.workspace_id = :p_ws AND wi.deleted_at IS NULL ORDER BY wi.created_at DESC",
            new { p_ws = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task CreateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct)
    {
        try
        {
            using var c = await db.OpenAsync(ct);
            await c.ExecuteAsync(
                @"INSERT INTO workspace_integrations (id, workspace_id, actor_id, integration_id, metadata, config, installation_id, account_login,
                        account_type, account_avatar_url, created_by_id, updated_by_id)
                  VALUES (:p_id, :p_ws, :p_actor, :p_integ, :p_meta, :p_cfg, :p_inst, :p_login, :p_type, :p_avatar, :p_cb, :p_cb)",
                new
                {
                    p_id = w.Id.ToString(),
                    p_ws = w.WorkspaceId.ToString(),
                    p_actor = w.ActorId.ToString(),
                    p_integ = w.IntegrationId.ToString(),
                    p_meta = new ClobParam(J(w.Metadata)),
                    p_cfg = new ClobParam(J(w.Config)),
                    p_inst = w.InstallationId,
                    p_login = w.AccountLogin,
                    p_type = w.AccountType,
                    p_avatar = new ClobParam(w.AccountAvatarUrl),
                    p_cb = w.CreatedById?.ToString(),
                });
        }
        catch (OracleException e) when (e.Number == 1)
        {
            throw new DuplicateKeyException(e);
        }
    }

    /// <inheritdoc />
    public async Task UpdateWiAsync(WorkspaceIntegrationRow w, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"UPDATE workspace_integrations SET actor_id = :p_actor, metadata = :p_meta, config = :p_cfg, installation_id = :p_inst,
                     account_login = :p_login, account_type = :p_type, account_avatar_url = :p_avatar, suspended_at = :p_susp,
                     updated_by_id = :p_ub, updated_at = :p_now WHERE id = :p_id",
            new
            {
                p_actor = w.ActorId.ToString(),
                p_meta = new ClobParam(J(w.Metadata)),
                p_cfg = new ClobParam(J(w.Config)),
                p_inst = w.InstallationId,
                p_login = w.AccountLogin,
                p_type = w.AccountType,
                p_avatar = new ClobParam(w.AccountAvatarUrl),
                p_susp = w.SuspendedAt,
                p_ub = w.UpdatedById?.ToString(),
                p_now = DateTime.UtcNow,
                p_id = w.Id.ToString(),
            });
    }

    /// <summary>Un-deletes a soft-deleted row so the (workspace_id, integration_id) unique constraint doesn't block a re-install.</summary>
    public async Task<WorkspaceIntegrationRow?> ReviveWiAsync(Guid workspaceId, Guid integrationId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        var id = await c.QueryFirstOrDefaultAsync<string>(
            "SELECT id FROM workspace_integrations WHERE workspace_id = :p_ws AND integration_id = :p_integ AND deleted_at IS NOT NULL",
            new { p_ws = workspaceId.ToString(), p_integ = integrationId.ToString() });
        if (id is null)
        {
            return null;
        }
        await c.ExecuteAsync("UPDATE workspace_integrations SET deleted_at = NULL, suspended_at = NULL, updated_at = :p_now WHERE id = :p_id",
            new { p_now = DateTime.UtcNow, p_id = id });
        return await c.QueryFirstOrDefaultAsync<WorkspaceIntegrationRow>($"SELECT {WiCols} {WiFrom} WHERE wi.id = :p_id", new { p_id = id });
    }

    /// <inheritdoc />
    public async Task DeleteWiAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE workspace_integrations SET deleted_at = :p_now WHERE id = :p_id AND deleted_at IS NULL",
            new { p_now = DateTime.UtcNow, p_id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task MarkSuspendedAsync(Guid id, bool suspended, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE workspace_integrations SET suspended_at = :p_susp, updated_at = :p_now WHERE id = :p_id",
            new { p_susp = suspended ? DateTime.UtcNow : (DateTime?)null, p_now = DateTime.UtcNow, p_id = id.ToString() });
    }
}
