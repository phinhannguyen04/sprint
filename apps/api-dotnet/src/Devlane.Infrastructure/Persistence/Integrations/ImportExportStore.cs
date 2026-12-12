using Dapper;
using Devlane.Application.Integrations;
using Devlane.Domain.Integrations;

namespace Devlane.Infrastructure.Persistence.Integrations;

/// <summary>Port of ImporterStore + ExporterStore.</summary>
public sealed class ImportExportStore(IDbConnectionFactory db) : IImportExportStore
{
    private const string ImpCols = @"id, service, status, metadata, config, total_count, processed_count, error_count, error_message, source_filename,
        project_id, workspace_id, initiated_by_id, created_at, updated_at, created_by_id, updated_by_id";

    /// <inheritdoc />
    public async Task CreateImporterAsync(ImporterRow im, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO importers (id, service, status, data, total_count, source_filename, project_id, workspace_id, initiated_by_id, created_by_id, updated_by_id)
              VALUES (:p_id, :p_service, :p_status, :p_data, :p_total, :p_file, :p_proj, :p_ws, :p_init, :p_init, :p_init)",
            new
            {
                p_id = im.Id.ToString(),
                p_service = im.Service,
                p_status = im.Status,
                p_data = new ClobParam(im.Data ?? "{}"),
                p_total = im.TotalCount,
                p_file = im.SourceFilename,
                p_proj = im.ProjectId?.ToString(),
                p_ws = im.WorkspaceId.ToString(),
                p_init = im.InitiatedById.ToString(),
            });
        var fresh = await c.QuerySingleAsync<ImporterRow>($"SELECT {ImpCols} FROM importers WHERE id = :p_id", new { p_id = im.Id.ToString() });
        im.CreatedAt = fresh.CreatedAt;
        im.UpdatedAt = fresh.UpdatedAt;
    }

    /// <inheritdoc />
    public async Task<ImporterRow?> GetImporterAsync(Guid id, bool withData, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ImporterRow>(
            $"SELECT {ImpCols}{(withData ? ", data" : "")} FROM importers WHERE id = :p_id AND deleted_at IS NULL", new { p_id = id.ToString() });
    }

    /// <inheritdoc />
    public async Task<ImporterRow?> GetImporterByProjectAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return await c.QueryFirstOrDefaultAsync<ImporterRow>(
            $"SELECT {ImpCols} FROM importers WHERE id = :p_id AND project_id = :p_proj AND deleted_at IS NULL",
            new { p_id = id.ToString(), p_proj = projectId.ToString() });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImporterRow>> ListImportersByProjectAsync(Guid projectId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ImporterRow>(
            $"SELECT {ImpCols} FROM importers WHERE project_id = :p_proj AND deleted_at IS NULL ORDER BY created_at DESC", new { p_proj = projectId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task UpdateProgressAsync(ImporterRow im, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        im.UpdatedAt = DateTime.UtcNow;
        await c.ExecuteAsync(
            "UPDATE importers SET status = :p_status, processed_count = :p_proc, error_count = :p_err, error_message = :p_msg, updated_at = :p_now WHERE id = :p_id",
            new { p_status = im.Status, p_proc = im.ProcessedCount, p_err = im.ErrorCount, p_msg = new ClobParam(im.ErrorMessage), p_now = im.UpdatedAt, p_id = im.Id.ToString() });
    }

    /// <inheritdoc />
    public async Task CreateExporterAsync(ExporterRow e, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        await c.ExecuteAsync(
            @"INSERT INTO exporters (id, name, type, provider, status, filters, workspace_id, initiated_by_id)
              VALUES (:p_id, :p_name, :p_type, :p_provider, :p_status, :p_filters, :p_ws, :p_init)",
            new
            {
                p_id = e.Id.ToString(),
                p_name = e.Name,
                p_type = e.Type,
                p_provider = e.Provider,
                p_status = e.Status,
                p_filters = new ClobParam(e.Filters),
                p_ws = e.WorkspaceId.ToString(),
                p_init = e.InitiatedById.ToString(),
            });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExporterRow>> ListExportersAsync(Guid workspaceId, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ExporterRow>(
            @"SELECT id, name, type, provider, status, reason, filters, created_at, updated_at, workspace_id, initiated_by_id
              FROM exporters WHERE workspace_id = :p_ws ORDER BY created_at DESC", new { p_ws = workspaceId.ToString() })).AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExportIssueRow>> ListIssuesForExportAsync(Guid projectId, int offset, int count, CancellationToken ct)
    {
        using var c = await db.OpenAsync(ct);
        return (await c.QueryAsync<ExportIssueRow>(
            @"SELECT name, priority, start_date, target_date, sequence_id, state_id, created_at FROM issues
              WHERE project_id = :p_proj AND deleted_at IS NULL AND archived_at IS NULL AND is_draft = 0
              ORDER BY sort_order ASC, created_at DESC OFFSET :p_off ROWS FETCH NEXT :p_n ROWS ONLY",
            new { p_proj = projectId.ToString(), p_off = offset, p_n = count })).AsList();
    }
}
