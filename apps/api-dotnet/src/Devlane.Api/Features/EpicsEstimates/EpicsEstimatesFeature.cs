using System.Globalization;
using System.Text.Json;
using Devlane.Api.Features.Projects;
using Devlane.Api.Http;

namespace Devlane.Api.Features.EpicsEstimates;

/// <summary>Epics (is_epic work items), estimate systems, project intake (triage inbox) and backlog-refinement planning poker.</summary>
public sealed class EpicsEstimatesFeature : IFeature
{
    public void Register(IServiceCollection s, Config.AppConfig cfg)
    {
        s.AddSingleton<EpicStore>();
        s.AddSingleton<EstimateStore>();
        s.AddSingleton<IntakeStore>();
        s.AddSingleton<PokerStore>();
        s.AddSingleton<IssueSideEffects>();
        s.AddSingleton<EpicService>();
        s.AddSingleton<EstimateService>();
        s.AddSingleton<IntakeService>();
        s.AddSingleton<PokerService>();
    }

    private static IResult Err(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);
    private static IResult Bad(string msg, string? detail = null) => Results.Json(new { error = msg, detail }, statusCode: 400);

    private static async Task<IResult> Run(HttpContext c, string fail, Func<Task<IResult>> f)
    {
        try { return await f(); }
        catch (BadBody b) { return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400); }
        catch (EeException e) { return Err(e.Status, e.Message); }
        catch (ProjectException) { return Err(404, "Not found"); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("EpicsEstimates").LogError(ex, "{Fail}", fail);
            return Err(500, fail);
        }
    }

    private static bool Parse(string s, out Guid g) => Guid.TryParse(s, out g);

    private static Guid? GuidOf(Body b, string key)
    {
        var s = b.Str(key);
        if (s is null) return null;
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid request", $"invalid UUID for field {key}");
    }

    private static List<Guid>? GuidList(Body b, string key)
    {
        if (!b.Present(key)) return null;
        if (b.Root.GetProperty(key).ValueKind != JsonValueKind.Array) throw new BadBody("Invalid request", $"json: cannot unmarshal into field {key} of type []uuid.UUID");
        var list = new List<Guid>();
        foreach (var el in b.Root.GetProperty(key).EnumerateArray())
            list.Add(el.ValueKind == JsonValueKind.String && Guid.TryParse(el.GetString(), out var g) ? g : throw new BadBody("Invalid request", $"invalid UUID in field {key}"));
        return list;
    }

    private static List<EstimatePointInput>? Points(Body b)
    {
        if (!b.Present("points")) return null;
        var el = b.Root.GetProperty("points");
        if (el.ValueKind != JsonValueKind.Array) throw new BadBody("Invalid request", "json: cannot unmarshal into field points of type []estimatePointBody");
        var list = new List<EstimatePointInput>();
        foreach (var p in el.EnumerateArray())
        {
            if (p.ValueKind != JsonValueKind.Object) throw new BadBody("Invalid request", "json: cannot unmarshal into field points of type estimatePointBody");
            var pb = new Body(p);
            list.Add(new EstimatePointInput(pb.Int("key") ?? 0, pb.Str("value") ?? "", pb.Str("description") ?? ""));
        }
        return list;
    }

    private static async Task<Body> RequireBodyAsync(HttpContext c)
    {
        var b = await Body.ReadAsync(c);
        return b ?? throw new BadBody("Invalid request", "invalid JSON");
    }

    private static string RequiredName(Body b)
    {
        var n = b.Str("name");
        return string.IsNullOrEmpty(n) ? throw new BadBody("Invalid request", "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag") : n;
    }

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        MapEpics(api);
        MapEstimates(api);
        MapIntake(api);
        MapPoker(api);
    }

    // ---------------------------------------------------------------- epics
    private void MapEpics(RouteGroupBuilder api)
    {
        const string b = "/workspaces/{slug}/projects/{projectId}";

        api.MapGet(b + "/epics/", (string slug, string projectId, EpicService s, HttpContext c) => Run(c, "Failed to list epics", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            return Results.Ok((await s.ListAsync(slug, pid, c.Me().Id, c.RequestAborted)).Select(e => e.ToJson()).ToList());
        }));

        api.MapGet(b + "/epics-progress/", (string slug, string projectId, EpicService s, HttpContext c) => Run(c, "Failed to load epic progress", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            return Results.Ok(await s.ProgressAsync(slug, pid, c.Me().Id, c.RequestAborted));
        }));

        api.MapPost(b + "/epics/", (string slug, string projectId, EpicService s, HttpContext c) => Run(c, "Failed to create epic", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var body = await RequireBodyAsync(c);
            var name = RequiredName(body);
            var desc = body.Str("description") ?? ""; var prio = body.Str("priority") ?? "";
            var state = GuidOf(body, "state_id"); var asg = GuidList(body, "assignee_ids") ?? []; var lab = GuidList(body, "label_ids") ?? [];
            var e = await s.CreateAsync(slug, pid, c.Me().Id, name, desc, prio, state, asg, lab, c.RequestAborted);
            return Results.Json(e.ToJson(), statusCode: 201);
        }));

        api.MapGet(b + "/epics/{epicId}/", (string slug, string projectId, string epicId, EpicService s, HttpContext c) => Run(c, "Failed to get epic", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(epicId, out var eid)) return Err(400, "Invalid epic ID");
            return Results.Ok((await s.GetAsync(slug, pid, eid, c.Me().Id, c.RequestAborted)).ToJson());
        }));

        api.MapPatch(b + "/epics/{epicId}/", (string slug, string projectId, string epicId, EpicService s, HttpContext c) => Run(c, "Failed to update epic", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(epicId, out var eid)) return Err(400, "Invalid epic ID");
            var uid = c.Me().Id;
            await s.GetAsync(slug, pid, eid, uid, c.RequestAborted); // 404 before the body is read, like Go
            var body = await Body.ReadAsync(c); // Go ignored bind errors here
            string? name = null, prio = null, desc = null; Guid? state = null; List<Guid>? asg = null, lab = null;
            if (body is not null)
            {
                name = body.TryStr("name"); if (name == "") name = null;
                prio = body.TryStr("priority"); if (prio == "") prio = null;
                desc = body.TryStr("description");
                try { state = GuidOf(body, "state_id"); asg = GuidList(body, "assignee_ids"); lab = GuidList(body, "label_ids"); } catch (BadBody) { /* ignored */ }
            }
            return Results.Ok((await s.UpdateAsync(slug, pid, eid, uid, name, prio, desc, state, asg, lab, c.RequestAborted)).ToJson());
        }));

        api.MapDelete(b + "/epics/{epicId}/", (string slug, string projectId, string epicId, EpicService s, HttpContext c) => Run(c, "Failed to delete epic", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(epicId, out var eid)) return Err(400, "Invalid epic ID");
            await s.DeleteAsync(slug, pid, eid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }));

        api.MapGet(b + "/epics/{epicId}/issues/", (string slug, string projectId, string epicId, EpicService s, HttpContext c) => Run(c, "Failed to list epic issues", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(epicId, out var eid)) return Err(400, "Invalid epic ID");
            return Results.Ok((await s.ListChildrenAsync(slug, pid, eid, c.Me().Id, c.RequestAborted)).Select(e => e.ToJson()).ToList());
        }));

        api.MapPost(b + "/epics/{epicId}/issues/", (string slug, string projectId, string epicId, EpicService s, HttpContext c) => Run(c, "Failed to add issue to epic", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(epicId, out var eid)) return Err(400, "Invalid epic ID");
            var body = await RequireBodyAsync(c);
            var iid = GuidOf(body, "issue_id") ?? throw new BadBody("Invalid request", "Key: 'IssueID' Error:Field validation for 'IssueID' failed on the 'required' tag");
            await s.AddIssueAsync(slug, pid, eid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }));

        api.MapDelete(b + "/epics/{epicId}/issues/{issueId}/", (string slug, string projectId, string epicId, string issueId, EpicService s, HttpContext c) =>
            Run(c, "Failed to remove issue from epic", async () =>
            {
                if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
                if (!Parse(epicId, out var eid)) return Err(400, "Invalid epic ID");
                if (!Parse(issueId, out var iid)) return Err(400, "Invalid issue ID");
                await s.RemoveIssueAsync(slug, pid, eid, iid, c.Me().Id, c.RequestAborted);
                return Results.NoContent();
            }));
    }

    // ------------------------------------------------------------ estimates
    private void MapEstimates(RouteGroupBuilder api)
    {
        const string b = "/workspaces/{slug}/projects/{projectId}/estimates/";

        api.MapGet(b, (string slug, string projectId, EstimateService s, HttpContext c) => Run(c, "Failed to list estimates", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            return Results.Ok((await s.ListAsync(slug, pid, c.Me().Id, c.RequestAborted)).Select(e => e.ToJson()).ToList());
        }));

        api.MapPost(b, (string slug, string projectId, EstimateService s, HttpContext c) => Run(c, "Failed to create estimate", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var body = await RequireBodyAsync(c);
            var name = RequiredName(body);
            var e = await s.CreateAsync(slug, pid, c.Me().Id, name, body.Str("description") ?? "", body.Str("type") ?? "", body.Bool("last_used") ?? false,
                Points(body) ?? [], c.RequestAborted);
            return Results.Json(e.ToJson(), statusCode: 201);
        }));

        api.MapGet(b + "{pk}/", (string slug, string projectId, string pk, EstimateService s, HttpContext c) => Run(c, "Failed to load estimate", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(pk, out var id)) return Err(400, "Invalid estimate ID");
            return Results.Ok((await s.GetAsync(slug, pid, id, c.Me().Id, c.RequestAborted)).ToJson());
        }));

        api.MapPatch(b + "{pk}/", (string slug, string projectId, string pk, EstimateService s, HttpContext c) => Run(c, "Failed to update estimate", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(pk, out var id)) return Err(400, "Invalid estimate ID");
            var body = await RequireBodyAsync(c);
            var e = await s.UpdateAsync(slug, pid, id, c.Me().Id, body.Str("name"), body.Str("description"), body.Str("type"), body.Bool("last_used"), Points(body), c.RequestAborted);
            return Results.Ok(e.ToJson());
        }));

        api.MapDelete(b + "{pk}/", (string slug, string projectId, string pk, EstimateService s, HttpContext c) => Run(c, "Failed to delete estimate", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(pk, out var id)) return Err(400, "Invalid estimate ID");
            await s.DeleteAsync(slug, pid, id, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }));
    }

    // --------------------------------------------------------------- intake
    private static int[]? StatusFilter(string? v) => v switch
    {
        "pending" => [IntakeStore.Pending], "snoozed" => [IntakeStore.Snoozed], "accepted" => [IntakeStore.Accepted],
        "declined" => [IntakeStore.Declined], "duplicate" => [IntakeStore.Duplicate], _ => null,
    };

    private void MapIntake(RouteGroupBuilder api)
    {
        const string b = "/workspaces/{slug}/projects/{projectId}/intake-issues/";

        api.MapGet(b, (string slug, string projectId, IntakeService s, HttpContext c) => Run(c, "Intake request failed", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            return Results.Ok(await s.ListAsync(slug, pid, c.Me().Id, StatusFilter(c.Request.Query["status"].ToString()), c.RequestAborted));
        }));

        api.MapGet(b + "count/", (string slug, string projectId, IntakeService s, HttpContext c) => Run(c, "Intake request failed", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            return Results.Ok(new { pending = await s.PendingCountAsync(slug, pid, c.Me().Id, c.RequestAborted) });
        }));

        api.MapPatch(b + "{pk}/", (string slug, string projectId, string pk, IntakeService s, HttpContext c) => Run(c, "Intake request failed", async () =>
        {
            if (!Parse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Parse(pk, out var itemId)) return Err(400, "Invalid intake item ID");
            var body = await RequireBodyAsync(c);
            var action = body.Str("action");
            if (string.IsNullOrEmpty(action)) throw new BadBody("Invalid request", "Key: 'Action' Error:Field validation for 'Action' failed on the 'required' tag");
            DateTime? till = null;
            var tillStr = body.Str("snoozed_till");
            if (tillStr is not null)
            {
                if (!DateTimeOffset.TryParse(tillStr, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t))
                    throw new BadBody("Invalid request", "parsing time as RFC 3339 failed");
                till = t.UtcDateTime;
            }
            var dupStr = body.Str("duplicate_to_id");
            var uid = c.Me().Id; var ct = c.RequestAborted;
            switch (action)
            {
                case "accept": await s.AcceptAsync(slug, pid, itemId, uid, ct); break;
                case "decline": await s.DeclineAsync(slug, pid, itemId, uid, ct); break;
                case "snooze":
                    if (till is null) return Err(400, IntakeService.NeedSnooze);
                    await s.SnoozeAsync(slug, pid, itemId, uid, till.Value, ct); break;
                case "duplicate":
                    if (dupStr is null) return Err(400, IntakeService.NeedDup);
                    if (!Parse(dupStr, out var dup)) return Err(400, "Invalid duplicate_to_id");
                    await s.DuplicateAsync(slug, pid, itemId, uid, dup, ct); break;
                default: return Err(400, "Unknown action");
            }
            return Results.NoContent();
        }));
    }

    // ---------------------------------------------------------------- poker
    private void MapPoker(RouteGroupBuilder api)
    {
        const string b = "/workspaces/{slug}/projects/{projectId}/issues/{pk}/poker/";
        const string fail = "Planning poker request failed";

        Task<IResult> Go(HttpContext c, string slug, string projectId, string pk, Func<PokerService, Guid, Guid, Guid, Task<Dictionary<string, object?>>> f) =>
            Run(c, fail, async () =>
            {
                if (!Parse(projectId, out var p)) return Err(400, "Invalid project id");
                if (!Parse(pk, out var i)) return Err(400, "Invalid issue id");
                return Results.Ok(await f(c.RequestServices.GetRequiredService<PokerService>(), p, i, c.Me().Id));
            });

        api.MapGet(b, (string slug, string projectId, string pk, HttpContext c) =>
            Go(c, slug, projectId, pk, (s, p, i, u) => s.StateAsync(slug, p, i, u, c.RequestAborted)));
        api.MapPost(b + "start/", (string slug, string projectId, string pk, HttpContext c) =>
            Go(c, slug, projectId, pk, (s, p, i, u) => s.StartAsync(slug, p, i, u, c.RequestAborted)));
        api.MapPost(b + "reveal/", (string slug, string projectId, string pk, HttpContext c) =>
            Go(c, slug, projectId, pk, (s, p, i, u) => s.RevealAsync(slug, p, i, u, c.RequestAborted)));
        api.MapPost(b + "restart/", (string slug, string projectId, string pk, HttpContext c) =>
            Go(c, slug, projectId, pk, (s, p, i, u) => s.RestartAsync(slug, p, i, u, c.RequestAborted)));
        api.MapDelete(b + "vote/", (string slug, string projectId, string pk, HttpContext c) =>
            Go(c, slug, projectId, pk, (s, p, i, u) => s.RetractAsync(slug, p, i, u, c.RequestAborted)));

        async Task<string> ValueAsync(HttpContext c)
        {
            var body = await Body.ReadAsync(c);
            var v = body?.TryStr("value");
            return string.IsNullOrEmpty(v) ? throw new BadBody("Invalid request") : v;
        }

        api.MapPut(b + "vote/", (string slug, string projectId, string pk, HttpContext c) => Run(c, fail, async () =>
        {
            if (!Parse(projectId, out var p)) return Err(400, "Invalid project id");
            if (!Parse(pk, out var i)) return Err(400, "Invalid issue id");
            var v = await ValueAsync(c);
            return Results.Ok(await c.RequestServices.GetRequiredService<PokerService>().VoteAsync(slug, p, i, c.Me().Id, v, c.RequestAborted));
        }));
        api.MapPost(b + "finalize/", (string slug, string projectId, string pk, HttpContext c) => Run(c, fail, async () =>
        {
            if (!Parse(projectId, out var p)) return Err(400, "Invalid project id");
            if (!Parse(pk, out var i)) return Err(400, "Invalid issue id");
            var v = await ValueAsync(c);
            return Results.Ok(await c.RequestServices.GetRequiredService<PokerService>().FinalizeAsync(slug, p, i, c.Me().Id, v, c.RequestAborted));
        }));
    }
}
