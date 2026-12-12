using System.Text.Json.Nodes;
using Devlane.Application.Projects;
using Devlane.Domain.CyclesModules;

namespace Devlane.Application.CyclesModules;

public sealed class CycleService(ICycleStore cs, ProjectService projects)
{
    public static string ComputeStatus(DateTime? start, DateTime? end)
    {
        var now = DateTime.UtcNow;
        if (start is null && end is null) return "draft";
        if (end is { } e && e < now) return "completed";
        if (start is { } s && end is { } e2)
        {
            if (now >= s && now <= e2) return "current";
            if (s > now) return "upcoming";
        }
        if (start is { } s2 && s2 > now) return "upcoming";
        if (start is { } s3 && s3 <= now && (end is null || end >= now)) return "current";
        return "upcoming";
    }

    private static string Effective(Cycle cy) => cy.HasSnapshot() ? "completed" : ComputeStatus(cy.StartDate, cy.EndDate);

    private static void ValidateDates(DateTime? s, DateTime? e)
    {
        if (s is { } a && e is { } b && b < a) throw new CmException(CmError.InvalidDates);
    }

    private async Task<ProjectAccess> AccessAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        try { return await projects.GetWithRoleAsync(slug, projectId, userId, ct, wsMissingIsForbidden: true); }
        catch (ProjectException) { throw new CmException(CmError.NotFound); }
    }

    public async Task<IReadOnlyList<Cycle>> ListAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var list = await cs.ListByProjectAsync(projectId, ct);
        var counts = await cs.CountByProjectAsync(projectId, ct);
        foreach (var cy in list) { cy.Status = Effective(cy); cy.IssueCount = counts.GetValueOrDefault(cy.Id); }
        return list;
    }

    public async Task<Cycle> CreateAsync(string slug, Guid projectId, Guid userId, string name, string? description, DateTime? start, DateTime? end, CancellationToken ct)
    {
        var a = await AccessAsync(slug, projectId, userId, ct);
        ValidateDates(start, end);
        var cy = new Cycle
        {
            Name = name,
            Description = description,
            StartDate = start,
            EndDate = end,
            Status = "draft",
            ProjectId = projectId,
            WorkspaceId = a.Workspace.Id,
            OwnedById = userId,
            Timezone = "UTC",
            Version = 1,
        };
        await cs.CreateAsync(cy, ct);
        cy.Status = Effective(cy);
        return cy;
    }

    public async Task<Cycle> GetAsync(string slug, Guid projectId, Guid cycleId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var cy = await cs.GetByIdAsync(cycleId, ct);
        if (cy is null || cy.ProjectId != projectId) throw new CmException(CmError.NotFound);
        cy.Status = Effective(cy);
        cy.IssueCount = await cs.CountAsync(cy.Id, ct);
        return cy;
    }

    public async Task<Cycle> UpdateAsync(string slug, Guid projectId, Guid cycleId, Guid userId, string? name, string? description, DateField start, DateField end, CancellationToken ct)
    {
        var cy = await GetAsync(slug, projectId, cycleId, userId, ct);
        if (!string.IsNullOrEmpty(name)) cy.Name = name;
        if (!string.IsNullOrEmpty(description)) cy.Description = description;
        if (start.Set) cy.StartDate = start.Value;
        if (end.Set) cy.EndDate = end.Value;
        ValidateDates(cy.StartDate, cy.EndDate);
        await cs.UpdateAsync(cy, ct);
        cy.Status = Effective(cy);
        return cy;
    }

    public async Task DeleteAsync(string slug, Guid projectId, Guid cycleId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var cy = await cs.GetByIdAsync(cycleId, ct);
        if (cy is null || cy.ProjectId != projectId) throw new CmException(CmError.NotFound);
        await cs.DeleteAsync(cycleId, ct);
    }

    public async Task<List<Guid>> ListIssueIdsAsync(string slug, Guid projectId, Guid cycleId, Guid userId, CancellationToken ct)
    {
        await GetAsync(slug, projectId, cycleId, userId, ct);
        return await cs.ListCycleIssueIdsAsync(cycleId, ct);
    }

    public async Task AddIssueAsync(string slug, Guid projectId, Guid cycleId, Guid issueId, Guid userId, CancellationToken ct)
    {
        var cy = await GetAsync(slug, projectId, cycleId, userId, ct);
        if (await cs.IssueProjectAsync(issueId, ct) != projectId) throw new CmException(CmError.IssueNotFound);
        await cs.AddCycleIssueAsync(cy.Id, issueId, cy.ProjectId, cy.WorkspaceId, userId, ct);
    }

    public async Task RemoveIssueAsync(string slug, Guid projectId, Guid cycleId, Guid issueId, Guid userId, CancellationToken ct)
    {
        await GetAsync(slug, projectId, cycleId, userId, ct);
        await cs.RemoveCycleIssueAsync(cycleId, issueId, ct);
    }

    public async Task<(Cycle Cycle, int Moved)> CompleteAsync(string slug, Guid projectId, Guid cycleId, Guid? targetId, Guid userId, CancellationToken ct)
    {
        var cy = await GetAsync(slug, projectId, cycleId, userId, ct);
        Cycle? target = null;
        if (targetId is { } tid)
        {
            if (tid == cycleId) throw new CmException(CmError.InvalidTarget);
            target = await cs.GetByIdAsync(tid, ct);
            if (target is null || target.ProjectId != projectId) throw new CmException(CmError.InvalidTarget);
        }
        var dist = await cs.StateDistributionAsync(cycleId, ct);
        var snap = new JsonObject
        {
            ["total"] = dist.Values.Sum(),
            ["backlog"] = dist["backlog"],
            ["unstarted"] = dist["unstarted"],
            ["started"] = dist["started"],
            ["completed"] = dist["completed"],
            ["cancelled"] = dist["cancelled"],
            ["completed_at"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
        };
        cy.ProgressSnapshot = snap.ToJsonString();
        cy.Status = "completed";
        await cs.UpdateAsync(cy, ct);
        var moved = target is null ? 0 : await cs.TransferIncompleteAsync(cycleId, target, userId, ct);
        cy.Status = Effective(cy);
        cy.IssueCount = await cs.CountAsync(cy.Id, ct);
        return (cy, moved);
    }

    public async Task<Dictionary<string, object?>> ProgressAsync(string slug, Guid projectId, Guid cycleId, Guid userId, CancellationToken ct)
    {
        await GetAsync(slug, projectId, cycleId, userId, ct);
        var dist = await cs.StateDistributionAsync(cycleId, ct);
        var chart = await cs.CompletionChartAsync(cycleId, ct);
        return new Dictionary<string, object?>
        {
            ["total_issues"] = dist.Values.Sum(),
            ["completed_issues"] = dist["completed"],
            ["backlog_issues"] = dist["backlog"],
            ["started_issues"] = dist["started"],
            ["unstarted_issues"] = dist["unstarted"],
            ["cancelled_issues"] = dist["cancelled"],
            ["distribution"] = new Dictionary<string, object?> { ["completion_chart"] = chart, ["assignees"] = Array.Empty<object>(), ["labels"] = Array.Empty<object>() },
        };
    }

    public async Task<Dictionary<Guid, Dictionary<string, int>>> ProgressBulkAsync(string slug, Guid projectId, Guid userId, CancellationToken ct)
    {
        await AccessAsync(slug, projectId, userId, ct);
        var dist = await cs.DistributionByProjectAsync(projectId, ct);
        foreach (var m in dist.Values) m["total"] = m.Values.Sum();
        return dist;
    }
}
