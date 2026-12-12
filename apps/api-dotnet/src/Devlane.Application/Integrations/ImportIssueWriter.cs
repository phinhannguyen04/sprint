using Devlane.Application.Issues;
using Devlane.Application.Workspaces;

namespace Devlane.Application.Integrations;

/// <summary>Creates import rows through the Issues feature's IssueService (same path as Go's issues.Create: activity, notifications, webhooks).</summary>
public sealed class ImportIssueWriter(IWorkspaceStore workspaces, IssueService issues)
{
    /// <summary>Tạo một issue từ dữ liệu được nhập.</summary>
    public async Task CreateAsync(Guid workspaceId, Guid projectId, Guid userId, string name, string description, string priority, Guid? stateId, CancellationToken ct)
    {
        var slug = await workspaces.GetSlugByIdAsync(workspaceId, ct) ?? throw new InvalidOperationException("workspace not found");
        await issues.CreateAsync(slug, projectId, userId, name, description, priority, stateId, null, null, null, null, null, false, ct);
    }
}
