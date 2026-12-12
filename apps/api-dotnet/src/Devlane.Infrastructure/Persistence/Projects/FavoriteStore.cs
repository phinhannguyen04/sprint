using Dapper;
using Devlane.Application.Projects;
using Devlane.Domain.Projects;
using Oracle.ManagedDataAccess.Client;

namespace Devlane.Infrastructure.Persistence.Projects;

/// <summary>
/// Port of store.UserFavoriteStore. Generic AddEntity/RemoveEntity/ListEntityIds work for any entity_type
/// (project, cycle, module, issue_view, page, folder) so later features reuse them. Favorites are hard-deleted (no deleted_at).
/// </summary>
public sealed class FavoriteStore(IDbConnectionFactory db) : IFavoriteStore
{

    private const string Cols = @"id, name, type, entity_type, entity_identifier, is_folder, parent_id, sort_order, workspace_id, project_id, user_id,
        created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListEntityIdsByUserAsync(Guid userId, string entityType, Guid? workspaceId = null, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Guid>(
            "SELECT entity_identifier FROM user_favorites WHERE user_id = :usr AND entity_type = :et AND (:ws IS NULL OR workspace_id = :ws)",
            new { usr = userId.ToString(), et = entityType, ws = workspaceId?.ToString() })).AsList();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> ListProjectIdsByUserAsync(Guid userId, CancellationToken ct = default) => ListEntityIdsByUserAsync(userId, FavoriteTypes.TypeProject, null, ct);

    /// <inheritdoc />
    public async Task<bool> IsFavoritedAsync(Guid userId, string entityType, Guid entityId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM user_favorites WHERE user_id = :usr AND entity_type = :et AND entity_identifier = :eid",
            new { usr = userId.ToString(), et = entityType, eid = entityId.ToString() }) > 0;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserFavorite>> ListByUserAndWorkspaceAsync(Guid userId, Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<UserFavorite>(
            $"SELECT {Cols} FROM user_favorites WHERE user_id = :usr AND workspace_id = :ws ORDER BY sort_order ASC, created_at ASC",
            new { usr = userId.ToString(), ws = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<UserFavorite?> GetOwnedByIdAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<UserFavorite>(
            $"SELECT {Cols} FROM user_favorites WHERE id = :id AND user_id = :usr", new { id = id.ToString(), usr = userId.ToString() });
    }

    /// <summary>Idempotent insert (a duplicate (user, entity_type, entity_identifier) is a no-op); returns the persisted row.</summary>
    public async Task<UserFavorite> AddEntityAsync(UserFavorite f, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        if (f.Id == Guid.Empty)
        {
            f.Id = Guid.NewGuid();
        }
        var now = DateTime.UtcNow;
        try
        {
            await c.ExecuteAsync(
                @"INSERT INTO user_favorites (id, name, type, entity_type, entity_identifier, is_folder, parent_id, sort_order, workspace_id, project_id,
                    user_id, created_at, updated_at, created_by_id, updated_by_id)
                  VALUES (:id, :name, :type, :et, :eid, :folder, :parent, :sort, :ws, :pid, :usr, :now, :now, :createdBy, :updatedBy)",
                new
                {
                    id = f.Id.ToString(),
                    name = f.Name,
                    type = f.Type,
                    et = f.EntityType,
                    eid = f.EntityIdentifier.ToString(),
                    folder = f.IsFolder ? 1 : 0,
                    parent = f.ParentId?.ToString(),
                    sort = f.SortOrder,
                    ws = f.WorkspaceId.ToString(),
                    pid = f.ProjectId?.ToString(),
                    usr = f.UserId.ToString(),
                    now,
                    createdBy = f.CreatedById?.ToString(),
                    updatedBy = f.UpdatedById?.ToString(),
                });
        }
        catch (OracleException e) when (e.Number == 1) { /* already favorited */ }
        return await c.QueryFirstAsync<UserFavorite>(
            $"SELECT {Cols} FROM user_favorites WHERE user_id = :usr AND entity_type = :et AND entity_identifier = :eid",
            new { usr = f.UserId.ToString(), et = f.EntityType, eid = f.EntityIdentifier.ToString() });
    }

    /// <inheritdoc />
    public Task<UserFavorite> AddProjectAsync(Guid userId, Guid workspaceId, Guid projectId, CancellationToken ct = default) =>
        AddEntityAsync(new UserFavorite
        {
            Name = "project",
            Type = "project",
            EntityType = FavoriteTypes.TypeProject,
            EntityIdentifier = projectId,
            WorkspaceId = workspaceId,
            ProjectId = projectId,
            UserId = userId,
        }, ct);

    /// <inheritdoc />
    public Task<UserFavorite> CreateFolderAsync(UserFavorite f, CancellationToken ct = default)
    {
        f.IsFolder = true;
        f.EntityType = FavoriteTypes.TypeFolder;
        f.Type = FavoriteTypes.TypeFolder;
        f.EntityIdentifier = Guid.NewGuid();
        return AddEntityAsync(f, ct);
    }

    /// <inheritdoc />
    public async Task RemoveEntityAsync(Guid userId, string entityType, Guid entityId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("DELETE FROM user_favorites WHERE user_id = :usr AND entity_type = :et AND entity_identifier = :eid",
            new { usr = userId.ToString(), et = entityType, eid = entityId.ToString() });
    }

    /// <inheritdoc />
    public Task RemoveProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default) => RemoveEntityAsync(userId, FavoriteTypes.TypeProject, projectId, ct);

    private static readonly Dictionary<string, string> UpdCols = new() { ["name"] = "name", ["parent_id"] = "parent_id", ["sort_order"] = "sort_order" };

    /// <summary>Writes the given columns (name / parent_id / sort_order) for the user's favorite.</summary>
    public async Task UpdateOwnedAsync(Guid userId, Guid id, Dictionary<string, object?> fields, CancellationToken ct = default)
    {
        if (fields.Count == 0)
        {
            return;
        }
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        var sets = new List<string>();
        var i = 0;
        foreach (var (k, v) in fields)
        {
            var pn = "p" + i++;
            sets.Add($"{UpdCols[k]} = :{pn}");
            p.Add(pn, v);
        }
        p.Add("now", DateTime.UtcNow);
        p.Add("id", id.ToString());
        p.Add("usr", userId.ToString());
        await c.ExecuteAsync($"UPDATE user_favorites SET {string.Join(", ", sets)}, updated_at = :now WHERE id = :id AND user_id = :usr", p);
    }

    /// <summary>Removes the favorite; when a folder, its children first move to the top level.</summary>
    public async Task DeleteOwnedAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        await c.ExecuteAsync("UPDATE user_favorites SET parent_id = NULL WHERE user_id = :usr AND parent_id = :id",
            new { usr = userId.ToString(), id = id.ToString() }, tx);
        await c.ExecuteAsync("DELETE FROM user_favorites WHERE id = :id AND user_id = :usr", new { id = id.ToString(), usr = userId.ToString() }, tx);
        tx.Commit();
    }
}
