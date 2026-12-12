using Dapper;
using Devlane.Application.Projects;
using Devlane.Domain.Projects;

namespace Devlane.Infrastructure.Persistence.Projects;

/// <summary>Port of store.LabelStore.</summary>
public sealed class LabelStore(IDbConnectionFactory db) : ILabelStore
{
    private const string Cols = "id, name, description, project_id, workspace_id, parent_id, color, sort_order, created_at, updated_at";

    /// <inheritdoc />
    public async Task CreateAsync(ProjectLabel l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.CreatedAt = l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO labels (id, name, description, project_id, workspace_id, parent_id, color, sort_order, created_at, updated_at)
              VALUES (:id, :name, :description, :pid, :ws, :parent, :color, :sort, :now, :now)",
            new
            {
                id = l.Id.ToString(),
                name = l.Name,
                description = new ClobParam(l.Description),
                pid = l.ProjectId?.ToString(),
                ws = l.WorkspaceId.ToString(),
                parent = l.ParentId?.ToString(),
                color = l.Color,
                sort = l.SortOrder,
                now = l.CreatedAt,
            });
    }

    /// <inheritdoc />
    public async Task<ProjectLabel?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<ProjectLabel>($"SELECT {Cols} FROM labels WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProjectLabel>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ProjectLabel>(
            $"SELECT {Cols} FROM labels WHERE project_id = :pid AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC",
            new { pid = projectId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProjectLabel>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ProjectLabel>(
            $"SELECT {Cols} FROM labels WHERE workspace_id = :ws AND project_id IS NULL AND deleted_at IS NULL",
            new { ws = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateAsync(ProjectLabel l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE labels SET name = :name, description = :description, project_id = :pid, workspace_id = :ws, parent_id = :parent,
                color = :color, sort_order = :sort, updated_at = :now WHERE id = :id",
            new
            {
                id = l.Id.ToString(),
                name = l.Name,
                description = new ClobParam(l.Description),
                pid = l.ProjectId?.ToString(),
                ws = l.WorkspaceId.ToString(),
                parent = l.ParentId?.ToString(),
                color = l.Color,
                sort = l.SortOrder,
                now = l.UpdatedAt,
            });
    }

    /// <inheritdoc />
    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE labels SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }
}
