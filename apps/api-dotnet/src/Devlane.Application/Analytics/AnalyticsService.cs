using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Analytics;

/// <summary>Số liệu phân tích của workspace và project.</summary>
public sealed class AnalyticsService(IAnalyticsStore store, WorkspaceService wss, ProjectService projects)
{
    /// <summary>Lấy số liệu phân tích của cả workspace; người không phải quản trị chỉ thấy dữ liệu trong phạm vi của mình.</summary>
    public async Task<AnalyticsResult> WorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await wss.GetWithRoleAsync(slug, userId, ct);
        return await store.GetAsync(w.Id, null, userId, role >= Roles.Admin, ct);
    }

    /// <summary>Lấy số liệu phân tích của một project mà người dùng có quyền truy cập.</summary>
    public async Task<AnalyticsResult> ProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        return await store.GetAsync(a.Workspace.Id, projectId, userId, true, ct);
    }

    /// <summary>Lấy các dòng dữ liệu để xuất file cho cả workspace, giới hạn theo quyền của người gọi.</summary>
    public async Task<List<ExportRow>> ExportWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await wss.GetWithRoleAsync(slug, userId, ct);
        return await store.ExportAsync(w.Id, null, userId, role >= Roles.Admin, ct);
    }

    /// <summary>Lấy các dòng dữ liệu để xuất file cho một project mà người dùng có quyền truy cập.</summary>
    public async Task<List<ExportRow>> ExportProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        return await store.ExportAsync(a.Workspace.Id, projectId, userId, true, ct);
    }
}
