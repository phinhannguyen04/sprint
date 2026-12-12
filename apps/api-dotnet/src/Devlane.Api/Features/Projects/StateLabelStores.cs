using Dapper;
using Devlane.Api.Data;

namespace Devlane.Api.Features.Projects;

public sealed record StateSequence(Guid Id, double Sequence);

/// <summary>Port of store.StateStore.</summary>
public sealed class StateStore(IDbConnectionFactory db)
{
    private const string Cols = @"id, name, description, color, slug, project_id, workspace_id, created_at, updated_at, sequence, ""group"" AS group_name, ""default"" AS is_default";

    // group_name/is_default aliases avoid reserved-word property mapping issues; mapped below.
    private sealed class Row
    {
        public Guid Id { get; set; } public string Name { get; set; } = ""; public string? Description { get; set; } public string Color { get; set; } = "";
        public string? Slug { get; set; } public Guid ProjectId { get; set; } public Guid WorkspaceId { get; set; }
        public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } public double Sequence { get; set; }
        public string? GroupName { get; set; } public bool IsDefault { get; set; }
        public ProjectState To() => new()
        {
            Id = Id, Name = Name, Description = Description, Color = Color, Slug = Slug, ProjectId = ProjectId, WorkspaceId = WorkspaceId,
            CreatedAt = CreatedAt, UpdatedAt = UpdatedAt, Sequence = Sequence, Group = GroupName, Default = IsDefault,
        };
    }

    private sealed class ExistingState { public string Id { get; set; } = ""; public DateTime? DeletedAt { get; set; } }

    public async Task CreateAsync(ProjectState s, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        s.CreatedAt = s.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO states (id, name, color, project_id, workspace_id, created_at, updated_at, sequence, ""group"", ""default"")
              VALUES (:id, :name, :color, :pid, :ws, :now, :now, :seq, :grp, :def)",
            new
            {
                id = s.Id.ToString(), name = s.Name, color = s.Color, pid = s.ProjectId.ToString(), ws = s.WorkspaceId.ToString(),
                now = s.CreatedAt, seq = s.Sequence, grp = s.Group, def = s.Default ? 1 : 0,
            });
    }

    /// <summary>Inserts a default state, reviving a soft-deleted row with the same (name, project_id) so the UNIQUE constraint doesn't block reseeding.</summary>
    public async Task RestoreOrCreateByNameAndProjectAsync(ProjectState s, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        var ex = await c.QueryFirstOrDefaultAsync<ExistingState>(
            "SELECT id, deleted_at FROM states WHERE name = :name AND project_id = :pid",
            new { name = s.Name, pid = s.ProjectId.ToString() });
        if (ex is not null)
        {
            if (ex.DeletedAt is null) return;
            await c.ExecuteAsync(
                @"UPDATE states SET color = :color, sequence = :seq, ""group"" = :grp, ""default"" = :def, workspace_id = :ws,
                    deleted_at = NULL, updated_at = :now WHERE id = :id",
                new { color = s.Color, seq = s.Sequence, grp = s.Group, def = s.Default ? 1 : 0, ws = s.WorkspaceId.ToString(), now = DateTime.UtcNow, id = ex.Id });
            return;
        }
        try { await CreateAsync(s, ct); }
        catch (Oracle.ManagedDataAccess.Client.OracleException e) when (e.Number == 1) { /* raced: ON CONFLICT DO NOTHING */ }
    }

    public async Task<ProjectState?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QuerySingleOrDefaultAsync<Row>($"SELECT {Cols} FROM states WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() }))?.To();
    }

    public async Task<IReadOnlyList<ProjectState>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<Row>(
            $"SELECT {Cols} FROM states WHERE project_id = :pid AND deleted_at IS NULL ORDER BY sequence ASC, created_at ASC",
            new { pid = projectId.ToString() })).Select(r => r.To()).ToList();
    }

    /// <summary>The project's default state (lowest sequence if several), or null.</summary>
    public async Task<ProjectState?> GetDefaultByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryFirstOrDefaultAsync<Row>(
            $@"SELECT {Cols} FROM states WHERE project_id = :pid AND deleted_at IS NULL AND ""default"" = 1
               ORDER BY sequence ASC, created_at ASC", new { pid = projectId.ToString() }))?.To();
    }

    private static readonly Dictionary<string, string> FieldCols = new()
    {
        ["name"] = "name", ["color"] = "color", ["group"] = "\"group\"", ["sequence"] = "sequence", ["default"] = "\"default\"",
    };

    /// <summary>Writes only the given columns (name/color/group/sequence/default).</summary>
    public async Task UpdateFieldsAsync(Guid stateId, Dictionary<string, object?> fields, CancellationToken ct = default)
    {
        if (fields.Count == 0) return;
        using var c = await db.OpenAsync(ct);
        var p = new DynamicParameters();
        var sets = new List<string>();
        var i = 0;
        foreach (var (k, v) in fields)
        {
            var pn = "p" + i++;
            sets.Add($"{FieldCols[k]} = :{pn}");
            p.Add(pn, v is bool b ? (b ? 1 : 0) : v);
        }
        p.Add("now", DateTime.UtcNow);
        p.Add("id", stateId.ToString());
        await c.ExecuteAsync($"UPDATE states SET {string.Join(", ", sets)}, updated_at = :now WHERE id = :id AND deleted_at IS NULL", p);
    }

    public async Task ReorderSequencesAsync(Guid projectId, IReadOnlyList<StateSequence> items, CancellationToken ct = default)
    {
        if (items.Count == 0) return;
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        foreach (var it in items)
            await c.ExecuteAsync("UPDATE states SET sequence = :seq, updated_at = :now WHERE id = :id AND project_id = :pid AND deleted_at IS NULL",
                new { seq = it.Sequence, now = DateTime.UtcNow, id = it.Id.ToString(), pid = projectId.ToString() }, tx);
        tx.Commit();
    }

    /// <summary>Makes stateId the project's only default state.</summary>
    public async Task SetDefaultAsync(Guid projectId, Guid stateId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        using var tx = c.BeginTransaction();
        var now = DateTime.UtcNow;
        await c.ExecuteAsync(@"UPDATE states SET ""default"" = 0, updated_at = :now WHERE project_id = :pid AND deleted_at IS NULL",
            new { now, pid = projectId.ToString() }, tx);
        await c.ExecuteAsync(@"UPDATE states SET ""default"" = 1, updated_at = :now WHERE id = :id AND deleted_at IS NULL",
            new { now, id = stateId.ToString() }, tx);
        tx.Commit();
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE states SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }
}

/// <summary>Port of store.LabelStore.</summary>
public sealed class LabelStore(IDbConnectionFactory db)
{
    private const string Cols = "id, name, description, project_id, workspace_id, parent_id, color, sort_order, created_at, updated_at";

    public async Task CreateAsync(ProjectLabel l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.CreatedAt = l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"INSERT INTO labels (id, name, description, project_id, workspace_id, parent_id, color, sort_order, created_at, updated_at)
              VALUES (:id, :name, :description, :pid, :ws, :parent, :color, :sort, :now, :now)",
            new
            {
                id = l.Id.ToString(), name = l.Name, description = new ClobParam(l.Description), pid = l.ProjectId?.ToString(), ws = l.WorkspaceId.ToString(),
                parent = l.ParentId?.ToString(), color = l.Color, sort = l.SortOrder, now = l.CreatedAt,
            });
    }

    public async Task<ProjectLabel?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QuerySingleOrDefaultAsync<ProjectLabel>($"SELECT {Cols} FROM labels WHERE id = :id AND deleted_at IS NULL", new { id = id.ToString() });
    }

    public async Task<IReadOnlyList<ProjectLabel>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ProjectLabel>(
            $"SELECT {Cols} FROM labels WHERE project_id = :pid AND deleted_at IS NULL ORDER BY sort_order ASC, created_at ASC",
            new { pid = projectId.ToString() })).AsList();
    }

    public async Task<IReadOnlyList<ProjectLabel>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ProjectLabel>(
            $"SELECT {Cols} FROM labels WHERE workspace_id = :ws AND project_id IS NULL AND deleted_at IS NULL",
            new { ws = workspaceId.ToString() })).AsList();
    }

    public async Task UpdateAsync(ProjectLabel l, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        l.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            @"UPDATE labels SET name = :name, description = :description, project_id = :pid, workspace_id = :ws, parent_id = :parent,
                color = :color, sort_order = :sort, updated_at = :now WHERE id = :id",
            new
            {
                id = l.Id.ToString(), name = l.Name, description = new ClobParam(l.Description), pid = l.ProjectId?.ToString(), ws = l.WorkspaceId.ToString(),
                parent = l.ParentId?.ToString(), color = l.Color, sort = l.SortOrder, now = l.UpdatedAt,
            });
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync("UPDATE labels SET deleted_at = :now WHERE id = :id AND deleted_at IS NULL", new { now = DateTime.UtcNow, id = id.ToString() });
    }
}
