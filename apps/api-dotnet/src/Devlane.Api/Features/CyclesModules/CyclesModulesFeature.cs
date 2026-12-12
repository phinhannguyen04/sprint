using System.Globalization;
using System.Text.Json;
using Devlane.Api.Features.Projects;
using Devlane.Api.Http;

namespace Devlane.Api.Features.CyclesModules;

public sealed class CyclesModulesFeature : IFeature
{
    public void Register(IServiceCollection s, Config.AppConfig cfg)
    {
        s.AddSingleton<CycleStore>();
        s.AddSingleton<ModuleStore>();
        s.AddSingleton<CycleService>();
        s.AddSingleton<ModuleService>();
    }

    private static IResult Err(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);

    private static async Task<IResult> Run(HttpContext c, Func<Task<IResult>> f, string fail)
    {
        try { return await f(); }
        catch (BadBody b) { return b.Detail is null ? Err(400, b.Message) : Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400); }
        catch (CmException e)
        {
            return e.Code switch
            {
                CmError.NotFound => Err(404, "Not found"),
                CmError.InvalidDates => Err(400, c.Items.TryGetValue("cm.datemsg", out var m) ? (string)m! : "start date must be on or before the end date"),
                CmError.InvalidTarget => Err(400, "Invalid target cycle"),
                _ => Err(500, fail),
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("CyclesModules").LogError(ex, "{Fail}", fail);
            return Err(500, fail);
        }
    }

    // ---- request helpers ----
    private static readonly string[] Rfc3339 = ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"];

    private static DateTime? ParseTime(string? s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        if (DateTimeOffset.TryParseExact(s, Rfc3339, CultureInfo.InvariantCulture, DateTimeStyles.None, out var o)) return o.UtcDateTime;
        if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d)) return d;
        return null;
    }

    private static DateTime? ParseDateOnly(string? s) =>
        !string.IsNullOrEmpty(s) && DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : null;

    /// <summary>Port of parseUpdatableDate. absent -> unset; null/"" -> clear; unparsable -> 400.</summary>
    private static DateField UpdatableDate(Body b, string key, bool dateOnly)
    {
        if (!b.Root.TryGetProperty(key, out var v)) return default;
        if (v.ValueKind == JsonValueKind.Null) return new(true, null);
        if (v.ValueKind != JsonValueKind.String) throw new BadBody("Invalid " + key);
        var s = v.GetString()!.Trim();
        if (s == "") return new(true, null);
        var t = ParseTime(s) ?? throw new BadBody("Invalid " + key);
        if (dateOnly) t = DateTime.SpecifyKind(t.Date, DateTimeKind.Utc);
        return new(true, t);
    }

    /// <summary>Required body; Go's ShouldBindJSON error => 400 {error:"Invalid request", detail}.</summary>
    private static async Task<Body> Required(HttpContext c)
    {
        var b = await Body.ReadAsync(c);
        return b ?? throw new BadBody("Invalid request", "invalid JSON");
    }

    /// <summary>Optional body (empty PATCH allowed); only a malformed non-empty body is an error.</summary>
    private static async Task<Body> Optional(HttpContext c)
    {
        c.Request.EnableBuffering();
        using var sr = new StreamReader(c.Request.Body, leaveOpen: true);
        var text = await sr.ReadToEndAsync(c.RequestAborted);
        c.Request.Body.Position = 0;
        if (string.IsNullOrWhiteSpace(text)) return new Body(JsonDocument.Parse("{}").RootElement);
        return await Body.ReadAsync(c) ?? throw new BadBody("Invalid request", "invalid JSON");
    }

    private static string ReqName(Body b) =>
        b.Str("name") is { Length: > 0 } n ? n : throw new BadBody("Invalid request", "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag");

    private static bool Id(string s, string what, out Guid g, out IResult? err)
    {
        if (Guid.TryParse(s, out g)) { err = null; return true; }
        err = Err(400, "Invalid " + what); return false;
    }

    private static Guid? OptUuid(Body b, string key)
    {
        var s = b.Str(key);
        if (string.IsNullOrEmpty(s)) return null;
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid " + key, "must be a valid UUID");
    }

    private static List<Guid> UuidList(Body b, string key)
    {
        var res = new List<Guid>();
        if (!b.Root.TryGetProperty(key, out var v) || v.ValueKind == JsonValueKind.Null) return res;
        if (v.ValueKind != JsonValueKind.Array) throw new BadBody("Invalid request", $"json: cannot unmarshal into field {key} of type []string");
        foreach (var e in v.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.String) throw new BadBody("Invalid request", $"json: cannot unmarshal into field {key} of type string");
            var s = e.GetString();
            if (string.IsNullOrEmpty(s)) continue;
            res.Add(Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid " + key, "must be valid UUIDs"));
        }
        return res;
    }

    private static Guid IssueIdBody(Body b)
    {
        var s = b.Str("issue_id");
        if (string.IsNullOrEmpty(s)) throw new BadBody("Invalid request", "Key: 'IssueID' Error:Field validation for 'IssueID' failed on the 'required' tag");
        return Guid.TryParse(s, out var g) ? g : throw new BadBody("Invalid request", "invalid UUID");
    }

    private static IResult Json<T>(Dictionary<Guid, T> d) => Results.Json(d.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value));

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        const string P = "/workspaces/{slug}/projects/{projectId}";

        // ================= cycles =================
        api.MapGet(P + "/cycles/", (string slug, string projectId, CycleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : Results.Ok((await s.ListAsync(slug, pid, c.Me().Id, c.RequestAborted)).Select(x => x.ToJson()).ToList()), "Failed to list cycles"));

        api.MapGet(P + "/cycles-progress/", (string slug, string projectId, CycleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : Json(await s.ProgressBulkAsync(slug, pid, c.Me().Id, c.RequestAborted)), "Failed to load cycle progress"));

        api.MapPost(P + "/cycles/", (string slug, string projectId, CycleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            var b = await Required(c);
            var name = ReqName(b);
            var desc = b.Str("description");
            var sd = ParseTime(b.Str("start_date")); var ed = ParseTime(b.Str("end_date"));
            c.Items["cm.datemsg"] = "cycle start date must be on or before the end date";
            return Results.Json((await s.CreateAsync(slug, pid, c.Me().Id, name, desc, sd, ed, c.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create cycle"));

        api.MapGet(P + "/cycles/{cycleId}/", (string slug, string projectId, string cycleId, CycleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : !Id(cycleId, "cycle ID", out var cid, out e) ? e!
            : Results.Ok((await s.GetAsync(slug, pid, cid, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to get cycle"));

        api.MapPatch(P + "/cycles/{cycleId}/", (string slug, string projectId, string cycleId, CycleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(cycleId, "cycle ID", out var cid, out e)) return e!;
            var b = await Optional(c);
            var name = b.Str("name"); var desc = b.Str("description"); b.Str("status");
            var sd = UpdatableDate(b, "start_date", false); var ed = UpdatableDate(b, "end_date", false);
            c.Items["cm.datemsg"] = "cycle start date must be on or before the end date";
            return Results.Ok((await s.UpdateAsync(slug, pid, cid, c.Me().Id, name, desc, sd, ed, c.RequestAborted)).ToJson());
        }, "Failed to update cycle"));

        api.MapDelete(P + "/cycles/{cycleId}/", (string slug, string projectId, string cycleId, CycleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(cycleId, "cycle ID", out var cid, out e)) return e!;
            await s.DeleteAsync(slug, pid, cid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete cycle"));

        api.MapGet(P + "/cycles/{cycleId}/issues/", (string slug, string projectId, string cycleId, CycleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : !Id(cycleId, "cycle ID", out var cid, out e) ? e!
            : Results.Ok(await s.ListIssueIdsAsync(slug, pid, cid, c.Me().Id, c.RequestAborted)), "Failed to list cycle issues"));

        api.MapPost(P + "/cycles/{cycleId}/issues/", (string slug, string projectId, string cycleId, CycleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(cycleId, "cycle ID", out var cid, out e)) return e!;
            var iid = IssueIdBody(await Required(c));
            await s.AddIssueAsync(slug, pid, cid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to link cycle issue"));

        api.MapDelete(P + "/cycles/{cycleId}/issues/{issueId}/", (string slug, string projectId, string cycleId, string issueId, CycleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(cycleId, "cycle ID", out var cid, out e)) return e!;
            if (!Id(issueId, "issue ID", out var iid, out e)) return e!;
            await s.RemoveIssueAsync(slug, pid, cid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to unlink cycle issue"));

        api.MapPost(P + "/cycles/{cycleId}/transfer-issues/", (string slug, string projectId, string cycleId, CycleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(cycleId, "cycle ID", out var cid, out e)) return e!;
            var b = await Optional(c);
            Guid? target = null;
            var t = b.Str("target_cycle_id");
            if (!string.IsNullOrEmpty(t)) target = Guid.TryParse(t, out var tg) ? tg : throw new BadBody("Invalid target_cycle_id");
            var (cy, moved) = await s.CompleteAsync(slug, pid, cid, target, c.Me().Id, c.RequestAborted);
            return Results.Ok(new Dictionary<string, object?> { ["cycle"] = cy.ToJson(), ["transferred_count"] = moved });
        }, "Failed to complete cycle"));

        foreach (var suffix in new[] { "/cycles/{cycleId}/progress/", "/cycles/{cycleId}/cycle-progress/", "/cycles/{cycleId}/analytics" })
            api.MapGet(P + suffix, (string slug, string projectId, string cycleId, CycleService s, HttpContext c) => Run(c, async () =>
                !Id(projectId, "project ID", out var pid, out var e) ? e!
                : !Id(cycleId, "cycle ID", out var cid, out e) ? e!
                : Results.Ok(await s.ProgressAsync(slug, pid, cid, c.Me().Id, c.RequestAborted)), "Failed to get cycle progress"));

        // ================= modules =================
        api.MapGet(P + "/modules-progress/", (string slug, string projectId, ModuleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : Json(await s.ProgressBulkAsync(slug, pid, c.Me().Id, c.RequestAborted)), "Failed to load module progress"));

        api.MapGet(P + "/modules/", (string slug, string projectId, ModuleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : Results.Ok((await s.ListAsync(slug, pid, c.Me().Id, c.RequestAborted)).Select(x => x.ToJson()).ToList()), "Failed to list modules"));

        api.MapPost(P + "/modules/", (string slug, string projectId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            var b = await Required(c);
            var name = ReqName(b);
            var desc = b.Str("description"); var status = b.Str("status");
            var sd = ParseDateOnly(b.Str("start_date")); var td = ParseDateOnly(b.Str("target_date"));
            var lead = OptUuid(b, "lead_id");
            var members = UuidList(b, "member_ids");
            c.Items["cm.datemsg"] = "module start date must be on or before the target date";
            return Results.Json((await s.CreateAsync(slug, pid, c.Me().Id, name, desc, status, sd, td, lead, members, c.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create module"));

        api.MapGet(P + "/modules/{moduleId}/", (string slug, string projectId, string moduleId, ModuleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : !Id(moduleId, "module ID", out var mid, out e) ? e!
            : Results.Ok((await s.GetAsync(slug, pid, mid, c.Me().Id, c.RequestAborted)).ToJson()), "Failed to get module"));

        api.MapPatch(P + "/modules/{moduleId}/", (string slug, string projectId, string moduleId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            var b = await Optional(c);
            var name = b.Str("name"); var desc = b.Str("description"); var status = b.Str("status");
            var leadSet = b.Str("lead_id") is not null;
            var lead = OptUuid(b, "lead_id");
            var hasMembers = b.Root.TryGetProperty("member_ids", out var mv) && mv.ValueKind != JsonValueKind.Null;
            var members = hasMembers ? UuidList(b, "member_ids") : null;
            var sd = UpdatableDate(b, "start_date", true); var td = UpdatableDate(b, "target_date", true);
            c.Items["cm.datemsg"] = "module start date must be on or before the target date";
            return Results.Ok((await s.UpdateAsync(slug, pid, mid, c.Me().Id, name, desc, status, sd, td, leadSet, lead, members, c.RequestAborted)).ToJson());
        }, "Failed to update module"));

        api.MapDelete(P + "/modules/{moduleId}/", (string slug, string projectId, string moduleId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            await s.DeleteAsync(slug, pid, mid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete module"));

        api.MapGet(P + "/modules/{moduleId}/issues/", (string slug, string projectId, string moduleId, ModuleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : !Id(moduleId, "module ID", out var mid, out e) ? e!
            : Results.Ok(await s.ListIssueIdsAsync(slug, pid, mid, c.Me().Id, c.RequestAborted)), "Failed to list module issues"));

        api.MapPost(P + "/modules/{moduleId}/issues/", (string slug, string projectId, string moduleId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            var iid = IssueIdBody(await Required(c));
            await s.AddIssueAsync(slug, pid, mid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to link module issue"));

        api.MapDelete(P + "/modules/{moduleId}/issues/{issueId}/", (string slug, string projectId, string moduleId, string issueId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            if (!Id(issueId, "issue ID", out var iid, out e)) return e!;
            await s.RemoveIssueAsync(slug, pid, mid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to unlink module issue"));

        // ---- module links ----
        api.MapGet(P + "/modules/{moduleId}/links/", (string slug, string projectId, string moduleId, ModuleService s, HttpContext c) => Run(c, async () =>
            !Id(projectId, "project ID", out var pid, out var e) ? e!
            : !Id(moduleId, "module ID", out var mid, out e) ? e!
            : Results.Ok((await s.ListLinksAsync(slug, pid, mid, c.Me().Id, c.RequestAborted)).Select(x => x.ToJson()).ToList()), "Failed to list links"));

        api.MapPost(P + "/modules/{moduleId}/links/", (string slug, string projectId, string moduleId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            var b = await Required(c);
            var title = b.Str("title");
            var url = b.Str("url");
            if (string.IsNullOrEmpty(url)) throw new BadBody("Invalid request", "Key: 'URL' Error:Field validation for 'URL' failed on the 'required' tag");
            return Results.Json((await s.CreateLinkAsync(slug, pid, mid, c.Me().Id, title, url, c.RequestAborted)).ToJson(), statusCode: 201);
        }, "Failed to create link"));

        api.MapPatch(P + "/modules/{moduleId}/links/{linkId}/", (string slug, string projectId, string moduleId, string linkId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            if (!Id(linkId, "link ID", out var lid, out e)) return e!;
            var b = await Body.ReadAsync(c); // Go ignores bind errors here
            var title = b?.TryStr("title"); var url = b?.TryStr("url");
            return Results.Ok((await s.UpdateLinkAsync(slug, pid, mid, lid, c.Me().Id, title, url, c.RequestAborted)).ToJson());
        }, "Failed to update link"));

        api.MapDelete(P + "/modules/{moduleId}/links/{linkId}/", (string slug, string projectId, string moduleId, string linkId, ModuleService s, HttpContext c) => Run(c, async () =>
        {
            if (!Id(projectId, "project ID", out var pid, out var e)) return e!;
            if (!Id(moduleId, "module ID", out var mid, out e)) return e!;
            if (!Id(linkId, "link ID", out var lid, out e)) return e!;
            await s.DeleteLinkAsync(slug, pid, mid, lid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete link"));
    }
}
