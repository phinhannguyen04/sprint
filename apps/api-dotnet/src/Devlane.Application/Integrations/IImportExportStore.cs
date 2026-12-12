using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Persistence contract implemented by <c>ImportExportStore</c> in Devlane.Infrastructure.</summary>
public interface IImportExportStore
{
    /// <summary>Thêm một lượt nhập dữ liệu mới.</summary>
    Task CreateImporterAsync(ImporterRow im, CancellationToken ct);

    /// <summary>Lấy lượt nhập theo id, có thể kèm dữ liệu.</summary>
    Task<ImporterRow?> GetImporterAsync(Guid id, bool withData, CancellationToken ct);

    /// <summary>Lấy lượt nhập theo id trong một project.</summary>
    Task<ImporterRow?> GetImporterByProjectAsync(Guid projectId, Guid id, CancellationToken ct);

    /// <summary>Liệt kê các lượt nhập của project, mới nhất trước.</summary>
    Task<IReadOnlyList<ImporterRow>> ListImportersByProjectAsync(Guid projectId, CancellationToken ct);

    /// <summary>Cập nhật tiến độ và trạng thái của lượt nhập.</summary>
    Task UpdateProgressAsync(ImporterRow im, CancellationToken ct);

    /// <summary>Thêm một bản ghi xuất dữ liệu.</summary>
    Task CreateExporterAsync(ExporterRow e, CancellationToken ct);

    /// <summary>Liệt kê lịch sử xuất dữ liệu của workspace.</summary>
    Task<IReadOnlyList<ExporterRow>> ListExportersAsync(Guid workspaceId, CancellationToken ct);

    /// <summary>Lấy một trang issue của project để xuất file.</summary>
    Task<IReadOnlyList<ExportIssueRow>> ListIssuesForExportAsync(Guid projectId, int offset, int count, CancellationToken ct);
}
