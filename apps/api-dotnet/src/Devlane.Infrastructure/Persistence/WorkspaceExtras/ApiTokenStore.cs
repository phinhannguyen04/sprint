using System.Security.Cryptography;
using Dapper;
using Devlane.Application.Common.Security;
using Devlane.Application.WorkspaceExtras;
using Devlane.Domain.Users;

namespace Devlane.Infrastructure.Persistence.WorkspaceExtras;

/// <summary>Port of store.ApiTokenStore. Only the sha256-hex hash is stored; the plain token is returned once.</summary>
public sealed class ApiTokenStore(IDbConnectionFactory db) : IApiTokenStore
{
    private const string Cols = "id, label, description, is_active, last_used, user_id, workspace_id, expired_at, created_at";

    /// <summary>Sinh chuỗi token ngẫu nhiên.</summary>
    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    /// <inheritdoc />
    public async Task<string> CreateAsync(Guid userId, Guid? workspaceId, string label, string? description, DateTime? expiredAt, CancellationToken ct)
    {
        var plain = NewToken();
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO api_tokens (id, label, description, token, user_id, workspace_id, is_active, expired_at, created_by_id)
              VALUES (:id, :label, :description, :token, :userId, :ws, 1, :expiredAt, :createdBy)",
            new
            {
                id = Guid.NewGuid().ToString(),
                label,
                description = string.IsNullOrEmpty(description) ? null : description,
                token = ApiTokenHasher.HashToken(plain),
                userId = userId.ToString(),
                ws = workspaceId?.ToString(),
                expiredAt,
                createdBy = workspaceId is null ? null : userId.ToString(),
            });
        return plain;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiToken>> ListByUserAsync(Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ApiToken>($"SELECT {Cols} FROM api_tokens WHERE user_id = :u ORDER BY created_at DESC", new { u = userId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiToken>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ApiToken>($"SELECT {Cols} FROM api_tokens WHERE workspace_id = :w ORDER BY created_at DESC", new { w = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid tokenId, Guid userId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteAsync("DELETE FROM api_tokens WHERE id = :id AND user_id = :u", new { id = tokenId.ToString(), u = userId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteByWorkspaceAsync(Guid tokenId, Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteAsync("DELETE FROM api_tokens WHERE id = :id AND workspace_id = :w", new { id = tokenId.ToString(), w = workspaceId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<ApiToken?> GetActiveByHashAsync(string hash, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ApiToken>(
            $"SELECT {Cols} FROM api_tokens WHERE token = :h AND is_active = 1 AND (expired_at IS NULL OR expired_at > :now)",
            new { h = hash, now = DateTime.UtcNow });
    }

    /// <inheritdoc />
    public async Task UpdateLastUsedAsync(Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE api_tokens SET last_used = :now WHERE id = :id", new { now = DateTime.UtcNow, id = id.ToString() });
    }
}
