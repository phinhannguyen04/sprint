using System.Text.Json;
using Devlane.Api.Features.Infra;
using Devlane.Api.Features.Projects;
using Devlane.Api.Http;

namespace Devlane.Api.Features.Issues;

internal static class IssueBodyX
{
    private static BadBody Bad(string detail) => new("Invalid request", detail);

    public static Guid? Uuid(this Body b, string k)
    {
        var s = b.Str(k);
        if (s is null) return null;
        return Guid.TryParse(s, out var g) ? g : throw Bad($"invalid UUID format: {s}");
    }

    /// <summary>Array of uuid strings; null when absent/null.</summary>
    public static List<Guid>? UuidList(this Body b, string k)
    {
        if (!b.Root.TryGetProperty(k, out var v) || v.ValueKind == JsonValueKind.Null) return null;
        if (v.ValueKind != JsonValueKind.Array) throw Bad($"json: cannot unmarshal into field {k} of type []uuid.UUID");
        var res = new List<Guid>();
        foreach (var e in v.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.String || !Guid.TryParse(e.GetString(), out var g)) throw Bad($"invalid UUID in field {k}");
            res.Add(g);
        }
        return res;
    }

    public static string RequiredDetail(string field) => $"Key: '{field}' Error:Field validation for '{field}' failed on the 'required' tag";

    /// <summary>Port of handler.parseUpdatableDate. ok=false -> 400.</summary>
    public static (bool Set, DateTime? Value, bool Ok) UpdatableDate(this Body b, string k)
    {
        if (!b.Root.TryGetProperty(k, out var v)) return (false, null, true);
        if (v.ValueKind == JsonValueKind.Null) return (true, null, true);
        if (v.ValueKind != JsonValueKind.String) return (false, null, false);
        var s = v.GetString()!.Trim();
        if (s == "") return (true, null, true);
        if (DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dto) && s.Contains('T'))
            return (true, dto.DateTime.Date, true);
        if (DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) return (true, d, true);
        return (false, null, false);
    }
}

public sealed class IssuesFeature : IFeature
{
    public void Register(IServiceCollection s, Config.AppConfig cfg)
    {
        s.AddSingleton<IssueStore>();
        s.AddSingleton<IssueActivityStore>();
        s.AddSingleton<CommentStore>();
        s.AddSingleton<CommentReactionStore>();
        s.AddSingleton<IssueSubscriberStore>();
        s.AddSingleton<AttachmentStore>();
        s.AddSingleton<UserRecentVisitStore>();
        s.AddSingleton<SearchStore>();
        s.AddSingleton<IssueService>();
        s.AddSingleton<CommentService>();
        s.AddSingleton<AttachmentService>();
        s.AddSingleton<IAttachmentDownloadAuthorizer>(sp => sp.GetRequiredService<AttachmentService>());
        s.AddSingleton<SearchService>();
        s.AddSingleton<RecentVisitService>();
    }

    private static IResult Err(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);
    private static IResult Detail(string error, string? detail) => Results.Json(new { error, detail }, statusCode: 400);

    private static readonly (IssueError, int, string)[] None = [];

    private static async Task<IResult> Run(HttpContext c, Func<Task<IResult>> f, string fail, params (IssueError Code, int Status, string Msg)[] map)
    {
        try { return await f(); }
        catch (BadBody b) { return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400); }
        catch (IssueException e)
        {
            foreach (var m in map) if (m.Code == e.Code) return Err(m.Status, m.Msg);
            return Err(500, fail);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Issues").LogError(ex, "{Fail}", fail);
            return Err(500, fail);
        }
    }

    private static (IssueError, int, string)[] Nf(string msg) => [(IssueError.Denied, 404, msg), (IssueError.IssueNotFound, 404, msg)];
    private static (IssueError, int, string)[] Invalid =>
    [
        (IssueError.InvalidState, 400, "invalid state for project"), (IssueError.InvalidLabel, 400, "invalid label for project"),
        (IssueError.InvalidParent, 400, "invalid parent for project"), (IssueError.InvalidAssignee, 400, "assignee is not a workspace member"),
        (IssueError.InvalidPriority, 400, "invalid priority"),
    ];
    private static (IssueError, int, string)[] Cat(params (IssueError, int, string)[][] parts) => parts.SelectMany(p => p).ToArray();

    private static (int Limit, int Offset) Paging(HttpContext c)
    {
        _ = int.TryParse(c.Request.Query["limit"], out var limit);
        _ = int.TryParse(c.Request.Query["offset"], out var offset);
        if (c.Request.Query["limit"].Count == 0) limit = 50;
        if (limit <= 0 || limit > 100) limit = 50;
        return (limit, offset);
    }

    private static IResult Ok(Dictionary<string, object?> d) => Results.Ok(d);
    private static IResult JsonList<T>(IEnumerable<T> xs, Func<T, Dictionary<string, object?>> f) => Results.Ok(xs.Select(f).ToList());

    private static bool Ids(string projectId, string pk, out Guid pid, out Guid iid, out IResult? err, string pkErr = "Invalid issue ID")
    {
        iid = Guid.Empty;
        if (!Guid.TryParse(projectId, out pid)) { err = Err(400, "Invalid project ID"); return false; }
        if (!Guid.TryParse(pk, out iid)) { err = Err(400, pkErr); return false; }
        err = null;
        return true;
    }

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        const string P = "/workspaces/{slug}/projects/{projectId}";

        // ---------- workspace-level lists ----------
        api.MapGet("/workspaces/{slug}/draft-issues/", (string slug, IssueService s, HttpContext c) => Run(c, async () =>
        {
            var (l, o) = Paging(c);
            return JsonList(await s.ListDraftsForWorkspaceAsync(slug, c.Me().Id, l, o, c.RequestAborted), i => i.ToJson());
        }, "Failed to list draft issues", (IssueError.WorkspaceDenied, 404, "Not found")));

        api.MapGet("/workspaces/{slug}/archived-issues/", (string slug, IssueService s, HttpContext c) => Run(c, async () =>
        {
            var (l, o) = Paging(c);
            return JsonList(await s.ListArchivedForWorkspaceAsync(slug, c.Me().Id, l, o, c.RequestAborted), i => i.ToJson());
        }, "Failed to list archived issues", (IssueError.WorkspaceDenied, 404, "Not found")));

        // ---------- issues ----------
        api.MapGet(P + "/issues/", (string slug, string projectId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var (l, o) = Paging(c);
            return JsonList(await s.ListAsync(slug, pid, c.Me().Id, l, o, c.RequestAborted), i => i.ToJson());
        }, "Failed to list issues", (IssueError.Denied, 404, "Not found")));

        api.MapPost(P + "/issues/", (string slug, string projectId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var name = b.Str("name");
            var description = b.Str("description");
            var priority = b.Str("priority");
            var stateId = b.Uuid("state_id");
            var parentId = b.Uuid("parent_id");
            var sd = b.Str("start_date");
            var td = b.Str("target_date");
            var assignees = b.UuidList("assignee_ids");
            var labels = b.UuidList("label_ids");
            var isDraft = b.Bool("is_draft") ?? false;
            if (string.IsNullOrEmpty(name)) return Detail("Invalid request", IssueBodyX.RequiredDetail("Name"));
            DateTime? start = null, target = null;
            if (!string.IsNullOrEmpty(sd))
            {
                if (!DateTime.TryParseExact(sd, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) return Err(400, "Invalid start_date");
                start = d;
            }
            if (!string.IsNullOrEmpty(td))
            {
                if (!DateTime.TryParseExact(td, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) return Err(400, "Invalid target_date");
                target = d;
            }
            var issue = await s.CreateAsync(slug, pid, c.Me().Id, name, description ?? "", priority ?? "", stateId, assignees, labels, start, target, parentId, isDraft, c.RequestAborted);
            return Results.Json(issue.ToJson(), statusCode: 201);
        }, "Failed to create issue", Cat([(IssueError.Denied, 404, "Not found")], Invalid)));

        api.MapGet(P + "/issues/{pk}/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : Ok((await s.GetAsync(slug, pid, iid, c.Me().Id, c.RequestAborted)).ToJson()),
            "Failed to get issue", Nf("Issue not found")));

        api.MapPatch(P + "/issues/{pk}/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var patch = new IssuePatch();
            var name = b.Str("name");
            var descHtml = b.Str("description_html");
            var desc = b.Str("description");
            var priority = b.Str("priority");
            patch.StateId = b.Uuid("state_id");
            patch.ParentId = b.Uuid("parent_id");
            var sd = b.UpdatableDate("start_date");
            var td = b.UpdatableDate("target_date");
            patch.AssigneeIds = b.UuidList("assignee_ids");
            patch.LabelIds = b.UuidList("label_ids");
            patch.IsDraft = b.Bool("is_draft");
            var type = b.Str("type");
            var est = b.Str("estimate_point_id");
            patch.SortOrder = b.Dbl("sort_order");
            if (!string.IsNullOrEmpty(name)) patch.Name = name;
            if (!string.IsNullOrEmpty(priority)) patch.Priority = priority;
            patch.Description = descHtml ?? desc;
            if (!sd.Ok) return Err(400, "Invalid start_date");
            if (!td.Ok) return Err(400, "Invalid target_date");
            (patch.StartDateSet, patch.StartDate) = (sd.Set, sd.Value);
            (patch.TargetDateSet, patch.TargetDate) = (td.Set, td.Value);
            if (!string.IsNullOrEmpty(type)) patch.Type = type;
            if (est is not null)
            {
                patch.EstimateSet = true;
                if (est != "")
                {
                    if (!Guid.TryParse(est, out var g)) return Err(400, "Invalid estimate_point_id");
                    patch.EstimatePointId = g;
                }
            }
            return Ok((await s.UpdateAsync(slug, pid, iid, c.Me().Id, patch, c.RequestAborted)).ToJson());
        }, "Failed to update issue", Cat(Nf("Issue not found"), Invalid)));

        api.MapDelete(P + "/issues/{pk}/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            await s.DeleteAsync(slug, pid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete issue", Nf("Issue not found")));

        // ---------- assignees ----------
        api.MapGet(P + "/issues/{pk}/assignees/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : Results.Ok(await s.ListAssigneesAsync(slug, pid, iid, c.Me().Id, c.RequestAborted)),
            "Failed to list assignees", Nf("Issue not found")));

        api.MapPost(P + "/issues/{pk}/assignees/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var aid = b.Uuid("assignee_id");
            if (aid is null || aid == Guid.Empty) return Detail("Invalid request", IssueBodyX.RequiredDetail("AssigneeID"));
            await s.AddAssigneeAsync(slug, pid, iid, c.Me().Id, aid.Value, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to add assignee", Nf("Issue not found")));

        api.MapPut(P + "/issues/{pk}/assignees/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            await s.ReplaceAssigneesAsync(slug, pid, iid, c.Me().Id, b.UuidList("assignee_ids") ?? [], c.RequestAborted);
            return Results.NoContent();
        }, "Failed to update assignees", Nf("Issue not found")));

        api.MapDelete(P + "/issues/{pk}/assignees/{assigneeId}/", (string slug, string projectId, string pk, string assigneeId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            if (!Guid.TryParse(assigneeId, out var aid)) return Err(400, "Invalid assignee ID");
            await s.RemoveAssigneeAsync(slug, pid, iid, c.Me().Id, aid, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove assignee", Nf("Issue not found")));

        // ---------- description versions ----------
        api.MapGet(P + "/issues/{pk}/description-versions/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await s.ListDescriptionVersionsAsync(slug, pid, iid, c.Me().Id, c.RequestAborted), v => v.ToJson()),
            "Failed to list description versions", Nf("Issue not found")));

        api.MapPost(P + "/issues/{pk}/description-versions/{versionId}/restore/", (string slug, string projectId, string pk, string versionId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            if (!Guid.TryParse(versionId, out var vid)) return Err(400, "Invalid version ID");
            return Ok((await s.RestoreDescriptionVersionAsync(slug, pid, iid, vid, c.Me().Id, c.RequestAborted)).ToJson());
        }, "Failed to restore description version", Nf("Issue not found")));

        // ---------- activities / subscriptions ----------
        api.MapGet(P + "/issues/{pk}/activities/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await s.ListActivitiesAsync(slug, pid, iid, c.Me().Id, c.RequestAborted), a => a.ToJson()),
            "Failed to list activities", Nf("Issue not found")));

        api.MapGet(P + "/issues/{pk}/subscribe/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e!
            : Results.Ok(new Dictionary<string, object?> { ["subscribed"] = await s.IsSubscribedAsync(slug, pid, iid, c.Me().Id, c.RequestAborted) }),
            "Failed to check subscription", Nf("Issue not found")));

        api.MapPost(P + "/issues/{pk}/subscribe/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            await s.SubscribeAsync(slug, pid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to subscribe", Nf("Issue not found")));

        api.MapDelete(P + "/issues/{pk}/subscribe/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            await s.UnsubscribeAsync(slug, pid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to unsubscribe", Nf("Issue not found")));

        // ---------- relations ----------
        api.MapGet(P + "/issues/{pk}/issue-relation/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : Results.Ok(await s.ListRelationsAsync(slug, pid, iid, c.Me().Id, c.RequestAborted)),
            "Failed to list relations", Nf("Not found")));

        api.MapPost(P + "/issues/{pk}/issue-relation/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var type = b.Str("relation_type");
            var list = b.UuidList("issues");
            if (string.IsNullOrEmpty(type)) return Detail("Invalid request", IssueBodyX.RequiredDetail("RelationType"));
            if (list is null) return Detail("Invalid request", IssueBodyX.RequiredDetail("Issues"));
            var added = await s.CreateRelationsAsync(slug, pid, iid, c.Me().Id, type, list, c.RequestAborted);
            return Results.Json(added.Select(i => i.ToJson()).ToList(), statusCode: 201);
        }, "Failed to create relations", Nf("Not found")));

        api.MapPost(P + "/issues/{pk}/remove-relation/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var type = b.Str("relation_type");
            var rel = b.Uuid("related_issue");
            if (string.IsNullOrEmpty(type)) return Detail("Invalid request", IssueBodyX.RequiredDetail("RelationType"));
            if (rel is null || rel == Guid.Empty) return Detail("Invalid request", IssueBodyX.RequiredDetail("RelatedIssue"));
            await s.RemoveRelationAsync(slug, pid, iid, c.Me().Id, type, rel.Value, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove relation", Nf("Not found")));

        // ---------- links (issues + epics) ----------
        foreach (var (seg, pkName) in new[] { ("/issues/{pk}/issue-links/", "pk"), ("/epics/{pk}/links/", "pk") })
            MapLinks(api, P + seg);

        // ---------- reactions ----------
        api.MapGet(P + "/issues/{pk}/reactions/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await s.ListReactionsAsync(slug, pid, iid, c.Me().Id, c.RequestAborted), r => r.ToJson("issue_id")),
            "Failed to list reactions", Nf("Not found")));

        api.MapPost(P + "/issues/{pk}/reactions/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            var re = b?.Str("reaction");
            if (string.IsNullOrEmpty(re)) return Err(400, "Invalid request");
            var r = await s.AddReactionAsync(slug, pid, iid, c.Me().Id, re, c.RequestAborted);
            return Results.Json(r.ToJson("issue_id"), statusCode: 201);
        }, "Failed to add reaction", [.. Nf("Not found"), (IssueError.ReactionExists, 409, "Already reacted")]));

        api.MapDelete(P + "/issues/{pk}/reactions/{reaction}/", (string slug, string projectId, string pk, string reaction, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            if (reaction == "") return Err(400, "Reaction is required");
            await s.RemoveReactionAsync(slug, pid, iid, c.Me().Id, reaction, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove reaction", Nf("Not found")));

        // ---------- archive / convert / move ----------
        api.MapPost(P + "/issues/{pk}/archive/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            await s.ArchiveAsync(slug, pid, iid, c.Me().Id, true, c.RequestAborted);
            return Results.Ok(new { status = "archived" });
        }, "Failed to archive work item", Nf("Not found")));

        api.MapDelete(P + "/issues/{pk}/archive/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            await s.ArchiveAsync(slug, pid, iid, c.Me().Id, false, c.RequestAborted);
            return Results.Ok(new { status = "restored" });
        }, "Failed to restore work item", Nf("Not found")));

        api.MapPost(P + "/issues/{pk}/convert/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            bool? isEpic = null;
            try { isEpic = (await Body.ReadAsync(c))?.Bool("is_epic"); } catch (BadBody) { }
            if (isEpic is null) return Err(400, "is_epic is required");
            return Ok((await s.ConvertAsync(slug, pid, iid, c.Me().Id, isEpic.Value, c.RequestAborted)).ToJson());
        }, "Failed to convert work item", [.. Nf("Not found"), (IssueError.EpicHasChildren, 409, "Move or remove the epic's work items before converting it back.")]));

        api.MapPost(P + "/issues/{pk}/move/", (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            string? target = null;
            try { target = (await Body.ReadAsync(c))?.Str("target_project_id"); } catch (BadBody) { }
            if (string.IsNullOrEmpty(target)) return Err(400, "target_project_id is required");
            if (!Guid.TryParse(target, out var tid)) return Err(400, "Invalid target project ID");
            return Ok((await s.MoveAsync(slug, pid, iid, c.Me().Id, tid, c.RequestAborted)).ToJson());
        }, "Failed to move work item", [.. Nf("Not found"), (IssueError.MoveSameProject, 400, "Work item is already in that project.")]));

        api.MapGet(P + "/archived-issues/", (string slug, string projectId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var (l, o) = Paging(c);
            return JsonList(await s.ListArchivedAsync(slug, pid, c.Me().Id, l, o, c.RequestAborted), i => i.ToJson());
        }, "Failed to list archived work items", Nf("Not found")));

        // ---------- bulk ----------
        api.MapPost(P + "/issues-bulk/update/", (string slug, string projectId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var (ids, b) = await BulkIds(c);
            if (ids is null) return Err(400, "issue_ids is required");
            var n = await s.BulkUpdateAsync(slug, pid, c.Me().Id, ids, b!.Str("priority"), b.Uuid("state_id"), c.RequestAborted);
            return Results.Ok(new { affected = n });
        }, "Failed to update work items", [.. Nf("Not found"), (IssueError.InvalidPriority, 400, "Invalid priority or state for this project"), (IssueError.InvalidState, 400, "Invalid priority or state for this project")]));

        api.MapPost(P + "/issues-bulk/archive/", (string slug, string projectId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var (ids, b) = await BulkIds(c);
            if (ids is null) return Err(400, "issue_ids is required");
            var archived = true;
            try { archived = b!.Bool("archived") ?? true; } catch (BadBody) { return Err(400, "issue_ids is required"); }
            return Results.Ok(new { affected = await s.BulkArchiveAsync(slug, pid, c.Me().Id, ids, archived, c.RequestAborted) });
        }, "Failed to archive work items", Nf("Not found")));

        api.MapPost(P + "/issues-bulk/delete/", (string slug, string projectId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var (ids, _) = await BulkIds(c);
            if (ids is null) return Err(400, "issue_ids is required");
            return Results.Ok(new { affected = await s.BulkDeleteAsync(slug, pid, c.Me().Id, ids, c.RequestAborted) });
        }, "Failed to delete work items", Nf("Not found")));

        api.MapPost(P + "/issues-bulk/reorder/", (string slug, string projectId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var (ids, _) = await BulkIds(c);
            if (ids is null) return Err(400, "issue_ids is required");
            await s.ReorderAsync(slug, pid, c.Me().Id, ids, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to reorder work items", Nf("Not found")));

        // ---------- comments ----------
        api.MapGet(P + "/issues/{pk}/comments/", (string slug, string projectId, string pk, CommentService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await s.ListAsync(slug, pid, iid, c.Me().Id, c.RequestAborted), x => x.ToJson()),
            "Failed to list comments", CommentNf));

        api.MapPost(P + "/issues/{pk}/comments/", (string slug, string projectId, string pk, CommentService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var text = b.Str("comment");
            var access = b.Str("access");
            if (string.IsNullOrEmpty(text)) return Detail("Invalid request", IssueBodyX.RequiredDetail("Comment"));
            return Results.Json((await s.CreateAsync(slug, pid, iid, c.Me().Id, text, access ?? "", c.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create comment", CommentNf));

        api.MapPatch(P + "/issues/{pk}/comments/{commentId}/", (string slug, string projectId, string commentId, CommentService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(commentId, out var cid)) return Err(400, "Invalid comment ID");
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var text = b.Str("comment");
            if (string.IsNullOrEmpty(text)) return Detail("Invalid request", IssueBodyX.RequiredDetail("Comment"));
            return Ok((await s.UpdateAsync(slug, pid, cid, c.Me().Id, text, c.RequestAborted)).ToJson());
        }, "Failed to update comment", CommentNf));

        api.MapDelete(P + "/issues/{pk}/comments/{commentId}/", (string slug, string projectId, string commentId, CommentService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(commentId, out var cid)) return Err(400, "Invalid comment ID");
            await s.DeleteAsync(slug, pid, cid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete comment", CommentNf));

        api.MapGet(P + "/issues/{pk}/comments/{commentId}/reactions/", (string slug, string projectId, string commentId, CommentService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(commentId, out var cid)) return Err(400, "Invalid comment ID");
            return JsonList(await s.ListReactionsAsync(slug, pid, cid, c.Me().Id, c.RequestAborted), r => r.ToJson("comment_id"));
        }, "Failed to list reactions"));

        api.MapPost(P + "/issues/{pk}/comments/{commentId}/reactions/", (string slug, string projectId, string commentId, CommentService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(commentId, out var cid)) return Err(400, "Invalid comment ID");
            var b = await Body.ReadAsync(c);
            var re = b?.Str("reaction");
            if (string.IsNullOrEmpty(re)) return Err(400, "Invalid request");
            return Results.Json((await s.AddReactionAsync(slug, pid, cid, c.Me().Id, re, c.RequestAborted)).ToJson("comment_id"), statusCode: 201);
        }, "Failed to add reaction", [.. CommentNf, (IssueError.ReactionExists, 409, "Already reacted")]));

        api.MapDelete(P + "/issues/{pk}/comments/{commentId}/reactions/{reaction}/", (string slug, string projectId, string commentId, string reaction, CommentService s, HttpContext c) => Run(c, async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(commentId, out var cid)) return Err(400, "Invalid comment ID");
            if (reaction == "") return Err(400, "Reaction is required");
            await s.RemoveReactionAsync(slug, pid, cid, c.Me().Id, reaction, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove reaction", CommentNf));

        // ---------- attachments (v2 assets API; issues + epics share the handler) ----------
        foreach (var kind in new[] { "issues", "epics" })
        {
            var A = $"/assets/v2/workspaces/{{slug}}/projects/{{projectId}}/{kind}/{{issueId}}/attachments/";
            api.MapGet(A, (string slug, string projectId, string issueId, AttachmentService s, HttpContext c) => Run(c, async () =>
            {
                if (!Ids(projectId, issueId, out var pid, out var iid, out var e)) return e!;
                return Results.Ok(await s.ListAsync(slug, pid, iid, c.Me().Id, c.RequestAborted));
            }, "Failed to list attachments", (IssueError.Denied, 404, "Not found")));

            api.MapPost(A, (string slug, string projectId, string issueId, AttachmentService s, HttpContext c) => Run(c, async () =>
            {
                if (!Ids(projectId, issueId, out var pid, out var iid, out var e)) return e!;
                var b = await Body.ReadAsync(c);
                if (b is null) return Detail("Invalid request", "invalid JSON");
                var name = b.Str("name");
                var size = b.Dbl("size") ?? 0;
                var type = b.Str("type");
                if (string.IsNullOrEmpty(name)) return Detail("Invalid request", IssueBodyX.RequiredDetail("Name"));
                return Results.Json(await s.InitiateUploadAsync(slug, pid, iid, c.Me().Id, name, size, type ?? "", c.RequestAborted), statusCode: 201);
            }, "Failed to initiate upload", (IssueError.Denied, 404, "Not found"), (IssueError.StorageNotConfigured, 503, "File storage is not configured")));

            api.MapPatch(A + "{assetId}/", (string slug, string projectId, string issueId, string assetId, AttachmentService s, HttpContext c) => Run(c, async () =>
            {
                if (!Ids(projectId, issueId, out var pid, out var iid, out var e)) return e!;
                if (!Guid.TryParse(assetId, out var aid)) return Err(400, "Invalid asset ID");
                await s.ConfirmUploadAsync(slug, pid, iid, aid, c.Me().Id, c.RequestAborted);
                return Results.NoContent();
            }, "Failed to confirm upload", (IssueError.Denied, 404, "Not found"), (IssueError.AttachmentNotFound, 404, "Not found")));

            api.MapDelete(A + "{assetId}/", (string slug, string projectId, string issueId, string assetId, AttachmentService s, HttpContext c) => Run(c, async () =>
            {
                if (!Ids(projectId, issueId, out var pid, out var iid, out var e)) return e!;
                if (!Guid.TryParse(assetId, out var aid)) return Err(400, "Invalid asset ID");
                await s.DeleteAsync(slug, pid, iid, aid, c.Me().Id, c.RequestAborted);
                return Results.NoContent();
            }, "Failed to delete attachment", (IssueError.Denied, 404, "Not found"), (IssueError.AttachmentNotFound, 404, "Not found")));
        }

        // ---------- search / recent visits ----------
        api.MapGet("/workspaces/{slug}/search/", (string slug, SearchService s, HttpContext c) => Run(c, async () =>
        {
            Guid? pid = null;
            var raw = c.Request.Query["project_id"].ToString();
            if (raw != "")
            {
                if (!Guid.TryParse(raw, out var g)) return Err(400, "Invalid project ID");
                pid = g;
            }
            var res = await s.SearchAsync(slug, c.Request.Query["query"].ToString(), pid, c.Me().Id, c.RequestAborted);
            return Results.Ok(new { results = res.ToJson() });
        }, "Search failed", (IssueError.Denied, 403, "Forbidden")));

        api.MapGet("/workspaces/{slug}/recent-visits/", (string slug, RecentVisitService s, HttpContext c) => Run(c, async () =>
        {
            var limit = 20;
            if (int.TryParse(c.Request.Query["limit"], out var n) && n > 0 && n <= 100) limit = n;
            return Results.Ok(await s.ListWithDetailsAsync(slug, c.Me().Id, limit, c.RequestAborted));
        }, "Failed to list recent visits", (IssueError.WorkspaceDenied, 404, "Not found")));

        api.MapPost("/workspaces/{slug}/recent-visits/", (string slug, RecentVisitService s, HttpContext c) => Run(c, async () =>
        {
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var name = b.Str("entity_name");
            var eid = b.Uuid("entity_identifier");
            var pid = b.Uuid("project_id");
            if (string.IsNullOrEmpty(name)) return Detail("Invalid request", IssueBodyX.RequiredDetail("EntityName"));
            await s.RecordVisitAsync(slug, c.Me().Id, name, eid, pid, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to record visit",
            (IssueError.WorkspaceDenied, 404, "Not found"), (IssueError.IssueNotFound, 404, "Not found"), (IssueError.Denied, 404, "Not found"), (IssueError.PageNotFound, 404, "Not found")));
    }

    private static readonly (IssueError, int, string)[] CommentNf = [(IssueError.Denied, 404, "Not found"), (IssueError.CommentNotFound, 404, "Not found")];

    private static async Task<(List<Guid>? Ids, Body? Body)> BulkIds(HttpContext c)
    {
        try
        {
            var b = await Body.ReadAsync(c);
            var ids = b?.UuidList("issue_ids");
            return ids is { Count: > 0 } ? (ids, b) : (null, b);
        }
        catch (BadBody) { return (null, null); }
    }

    private static void MapLinks(RouteGroupBuilder api, string template)
    {
        api.MapGet(template, (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
            !Ids(projectId, pk, out var pid, out var iid, out var e) ? e! : JsonList(await s.ListLinksAsync(slug, pid, iid, c.Me().Id, c.RequestAborted), l => l.ToJson()),
            "Failed to list links", Nf("Not found")));

        api.MapPost(template, (string slug, string projectId, string pk, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            var b = await Body.ReadAsync(c);
            if (b is null) return Detail("Invalid request", "invalid JSON");
            var title = b.Str("title");
            var url = b.Str("url");
            if (string.IsNullOrEmpty(url)) return Detail("Invalid request", IssueBodyX.RequiredDetail("URL"));
            return Results.Json((await s.CreateLinkAsync(slug, pid, iid, c.Me().Id, title ?? "", url, c.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create link", Nf("Not found")));

        api.MapPatch(template + "{linkId}/", (string slug, string projectId, string pk, string linkId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            if (!Guid.TryParse(linkId, out var lid)) return Err(400, "Invalid link ID");
            string? title = null, url = null;
            try { var b = await Body.ReadAsync(c); title = b?.Str("title"); url = b?.Str("url"); } catch (BadBody) { }
            return Ok((await s.UpdateLinkAsync(slug, pid, iid, lid, c.Me().Id, title ?? "", url ?? "", c.RequestAborted)).ToJson());
        }, "Failed to update link", Nf("Not found")));

        api.MapDelete(template + "{linkId}/", (string slug, string projectId, string pk, string linkId, IssueService s, HttpContext c) => Run(c, async () =>
        {
            if (!Ids(projectId, pk, out var pid, out var iid, out var e)) return e!;
            if (!Guid.TryParse(linkId, out var lid)) return Err(400, "Invalid link ID");
            await s.DeleteLinkAsync(slug, pid, iid, lid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete link", Nf("Not found")));
    }
}
