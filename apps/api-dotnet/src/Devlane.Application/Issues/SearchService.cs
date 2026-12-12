using Devlane.Application.Workspaces;
using Devlane.Domain.Workspaces;

namespace Devlane.Application.Issues;

/// <summary>Port of service.SearchService.</summary>
public sealed class SearchService(ISearchStore search, IWorkspaceStore workspaces)
{
    private const int PerGroupLimit = 25;

    /// <summary>Throws IssueException(Denied) for unknown workspace / non-member (handler answers 403).</summary>
    public async Task<SearchResults> SearchAsync(string slug, string query, Guid? projectId, Guid userId, CancellationToken ct)
    {
        var w = await workspaces.GetBySlugAsync(slug, ct) ?? throw new IssueException(IssueError.Denied);
        var role = await workspaces.GetMemberRoleAsync(w.Id, userId, ct) ?? throw new IssueException(IssueError.Denied);
        var q = query.Trim();
        if (q == "")
        {
            return new SearchResults();
        }
        return await search.SearchAsync(w.Id, q, projectId, PerGroupLimit, userId, role >= Roles.Admin, ct);
    }
}
