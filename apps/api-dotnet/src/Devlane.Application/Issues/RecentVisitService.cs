using Devlane.Application.Projects;
using Devlane.Application.Workspaces;

namespace Devlane.Application.Issues;

/// <summary>Port of service.RecentVisitService.</summary>
public sealed class RecentVisitService(IUserRecentVisitStore visits, IWorkspaceStore workspaces, IIssueStore issues, IProjectStore projects)
{
    /// <summary>Lấy id workspace sau khi kiểm tra người dùng là thành viên.</summary>
    private async Task<Guid> EnsureWorkspaceAsync(string slug, Guid userId, CancellationToken ct)
    {
        var w = await workspaces.GetBySlugAsync(slug, ct) ?? throw new IssueException(IssueError.WorkspaceDenied);
        if (await workspaces.GetMemberRoleAsync(w.Id, userId, ct) is null)
        {
            throw new IssueException(IssueError.WorkspaceDenied);
        }
        return w.Id;
    }

    /// <summary>Liệt kê các mục truy cập gần đây kèm tên hiển thị.</summary>
    public async Task<List<Dictionary<string, object?>>> ListWithDetailsAsync(string slug, Guid userId, int limit, CancellationToken ct)
    {
        var wsId = await EnsureWorkspaceAsync(slug, userId, ct);
        var list = await visits.ListAsync(wsId, userId, limit, ct);
        var res = new List<Dictionary<string, object?>>();
        foreach (var v in list)
        {
            string? title = null, ident = null;
            if (v.EntityIdentifier is { } id)
            {
                switch (v.EntityName)
                {
                    case "issue":
                        if (await issues.GetByIdAsync(id, ct) is { } issue && issue.WorkspaceId == v.WorkspaceId)
                        {
                            title = issue.Name;
                            if (await projects.GetByIdAsync(issue.ProjectId, ct) is { } p)
                            {
                                ident = $"{p.Identifier}-{issue.SequenceId}";
                            }
                        }
                        break;
                    case "project":
                        if (await projects.GetByIdAsync(id, ct) is { } proj && proj.WorkspaceId == v.WorkspaceId)
                        {
                            title = proj.Name;
                            if (!string.IsNullOrEmpty(proj.Identifier))
                            {
                                ident = proj.Identifier;
                            }
                        }
                        break;
                    case "page":
                        if (await visits.GetPageAsync(id, ct) is { } pg && pg.WorkspaceId == v.WorkspaceId)
                        {
                            title = pg.Name;
                        }
                        break;
                }
            }
            res.Add(v.ToJson(title, ident));
        }
        return res;
    }

    /// <summary>Ghi nhận một lượt truy cập của người dùng.</summary>
    public async Task RecordVisitAsync(string slug, Guid userId, string entityName, Guid? entityId, Guid? projectId, CancellationToken ct)
    {
        var wsId = await EnsureWorkspaceAsync(slug, userId, ct);
        if (projectId is { } pid && !await projects.IsInWorkspaceAsync(pid, wsId, ct))
        {
            throw new IssueException(IssueError.Denied);
        }
        if (entityId is { } eid)
        {
            switch (entityName)
            {
                case "issue":
                    var issue = await issues.GetByIdAsync(eid, ct);
                    if (issue is null || issue.WorkspaceId != wsId)
                    {
                        throw new IssueException(IssueError.IssueNotFound);
                    }
                    break;
                case "project":
                    if (!await projects.IsInWorkspaceAsync(eid, wsId, ct))
                    {
                        throw new IssueException(IssueError.Denied);
                    }
                    break;
                case "page":
                    var pg = await visits.GetPageAsync(eid, ct);
                    if (pg is null || pg.Value.WorkspaceId != wsId)
                    {
                        throw new IssueException(IssueError.PageNotFound);
                    }
                    break;
            }
        }
        await visits.UpsertAsync(wsId, userId, entityName, entityId, projectId, ct);
    }
}
