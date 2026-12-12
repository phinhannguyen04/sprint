using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>ImportExportStore</c> in Devlane.Infrastructure.</summary>
public interface IImportExportStore
{
    Task CreateImporterAsync(ImporterRow im, CancellationToken ct);

    Task<ImporterRow?> GetImporterAsync(Guid id, bool withData, CancellationToken ct);

    Task<ImporterRow?> GetImporterByProjectAsync(Guid projectId, Guid id, CancellationToken ct);

    Task<IReadOnlyList<ImporterRow>> ListImportersByProjectAsync(Guid projectId, CancellationToken ct);

    Task UpdateProgressAsync(ImporterRow im, CancellationToken ct);

    Task CreateExporterAsync(ExporterRow e, CancellationToken ct);

    Task<IReadOnlyList<ExporterRow>> ListExportersAsync(Guid workspaceId, CancellationToken ct);

    Task<IReadOnlyList<ExportIssueRow>> ListIssuesForExportAsync(Guid projectId, int offset, int count, CancellationToken ct);
}
