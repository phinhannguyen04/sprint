using Devlane.Application.Projects;
using Devlane.Application.Workspaces;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Analytics;

/// <summary>Port of service.AnalyticsService.</summary>
public sealed class AnalyticsService(IAnalyticsStore store, WorkspaceService wss, ProjectService projects)
{
    public async Task<AnalyticsResult> WorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await wss.GetWithRoleAsync(slug, userId, ct);
        return await store.GetAsync(w.Id, null, userId, role >= Roles.Admin, ct);
    }

    public async Task<AnalyticsResult> ProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        return await store.GetAsync(a.Workspace.Id, projectId, userId, true, ct);
    }

    public async Task<List<ExportRow>> ExportWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var (w, role) = await wss.GetWithRoleAsync(slug, userId, ct);
        return await store.ExportAsync(w.Id, null, userId, role >= Roles.Admin, ct);
    }

    public async Task<List<ExportRow>> ExportProjectAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        var a = await projects.GetWithRoleAsync(slug, projectId, userId, ct);
        return await store.ExportAsync(a.Workspace.Id, projectId, userId, true, ct);
    }
}
