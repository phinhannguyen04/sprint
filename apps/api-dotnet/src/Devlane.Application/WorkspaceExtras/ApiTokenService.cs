using Devlane.Application.Common;
using Devlane.Application.Workspaces;
using Devlane.Domain.Users;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.WorkspaceExtras;

/// <summary>API token của người dùng và service token của workspace.</summary>
public sealed class ApiTokenService(IApiTokenStore tokens, IWorkspaceStore ws)
{
    /// <summary>Liệt kê API token cá nhân.</summary>
    public Task<IReadOnlyList<ApiToken>> ListMineAsync(Guid userId, CancellationToken ct) => tokens.ListByUserAsync(userId, ct);

    /// <summary>Tạo API token cá nhân.</summary>
    public Task<string> CreateMineAsync(Guid userId, string label, string? description, DateTime? expiredAt, CancellationToken ct) =>
        tokens.CreateAsync(userId, null, label, description, expiredAt, ct);

    /// <summary>Thu hồi API token cá nhân.</summary>
    public async Task<bool> RevokeMineAsync(Guid id, Guid userId, CancellationToken ct) => await tokens.DeleteAsync(id, userId, ct);

    /// <summary>NotFound khi slug không tồn tại; Forbidden khi không phải thành viên hoặc không phải admin.</summary>
    private async Task<Workspace> AdminWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await ws.GetBySlugAsync(slug, ct) ?? throw new ServiceException<WsError>(WsError.NotFound);
        var role = await ws.GetMemberRoleAsync(w.Id, userId, ct);
        if (role is null || role < Roles.Admin)
        {
            throw new ServiceException<WsError>(WsError.Forbidden);
        }
        return w;
    }

    /// <summary>Liệt kê API token của workspace (chỉ quản trị).</summary>
    public async Task<IReadOnlyList<ApiToken>> ListWorkspaceAsync(string slug, Guid userId, CancellationToken ct) =>
        await tokens.ListByWorkspaceAsync((await AdminWorkspaceAsync(slug, userId, ct)).Id, ct);

    /// <summary>Tạo API token cho workspace (chỉ quản trị).</summary>
    public async Task<string> CreateWorkspaceAsync(string slug, Guid userId, string label, string? description, DateTime? expiredAt, CancellationToken ct)
    {
        var w = await AdminWorkspaceAsync(slug, userId, ct);
        return await tokens.CreateAsync(userId, w.Id, label, description, expiredAt, ct);
    }

    /// <summary>Thu hồi API token của workspace.</summary>
    public async Task RevokeWorkspaceAsync(string slug, Guid tokenId, Guid userId, CancellationToken ct)
    {
        var w = await AdminWorkspaceAsync(slug, userId, ct);
        if (!await tokens.DeleteByWorkspaceAsync(tokenId, w.Id, ct))
        {
            throw new ServiceException<ExError>(ExError.TokenNotFound);
        }
    }
}
