using System.Text.Json;
using System.Text.Json.Nodes;
using Devlane.Api.Http;

namespace Devlane.Api.Features.Projects;

internal sealed class BadBody(string error, string? detail = null) : Exception(error) { public string? Detail { get; } = detail; }

/// <summary>Lenient JSON object reader mirroring Go's typed binding: absent/null -> null, wrong type -> BadBody.</summary>
internal sealed class Body(JsonElement root)
{
    public JsonElement Root => root;
    public static async Task<Body?> ReadAsync(HttpContext c)
    {
        try
        {
            var el = await c.Request.ReadFromJsonAsync<JsonElement>(c.RequestAborted);
            return el.ValueKind == JsonValueKind.Object ? new Body(el) : null;
        }
        catch (JsonException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private bool Has(string k, out JsonElement v) => root.TryGetProperty(k, out v) && v.ValueKind != JsonValueKind.Null;
    private static BadBody Bad(string k, string t) => new("Invalid request", $"json: cannot unmarshal into field {k} of type {t}");

    public string? Str(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.String ? v.GetString() : throw Bad(k, "string");
    public bool? Bool(string k) => !Has(k, out var v) ? null : v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : throw Bad(k, "bool");
    public int? Int(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : throw Bad(k, "int");
    public short? Short(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number && v.TryGetInt16(out var i) ? i : throw Bad(k, "int16");
    public double? Dbl(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number ? v.GetDouble() : throw Bad(k, "float64");
    public JsonObject? Obj(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Object ? JsonNode.Parse(v.GetRawText())!.AsObject() : throw Bad(k, "object");
    public bool Present(string k) => Has(k, out _);

    /// <summary>Lenient variant: wrong types are treated as absent (Go ignored the bind error).</summary>
    public T? Try<T>(Func<Body, T?> f) where T : struct { try { return f(this); } catch (BadBody) { return null; } }
    public string? TryStr(string k) { try { return Str(k); } catch (BadBody) { return null; } }
}

public sealed class ProjectsFeature : IFeature
{
    public void Register(IServiceCollection s, Config.AppConfig cfg)
    {
        s.AddSingleton<ProjectStore>();
        s.AddSingleton<StateStore>();
        s.AddSingleton<LabelStore>();
        s.AddSingleton<FavoriteStore>();
        s.AddSingleton<ProjectService>();
        s.AddSingleton<StateService>();
        s.AddSingleton<LabelService>();
        s.AddSingleton<FavoriteService>();
    }

    private static IResult Err(int status, string msg) => Devlane.Api.Http.Api.Err(status, msg);
    private static (ProjectError, int, string)[] Nf(string msg) => [(ProjectError.NotFound, 404, msg), (ProjectError.Forbidden, 404, msg)];
    private static IResult Ok(Dictionary<string, object?> d) => Results.Ok(d);
    private static IResult List<T>(IEnumerable<T> xs, Func<T, Dictionary<string, object?>> f) => Results.Ok(xs.Select(f).ToList());

    private static async Task<IResult> Run(Func<Task<IResult>> f, string fail, params (ProjectError Code, int Status, string Msg)[] map)
    {
        try { return await f(); }
        catch (BadBody b) { return Results.Json(new { error = b.Message, detail = b.Detail }, statusCode: 400); }
        catch (ProjectException e)
        {
            foreach (var m in map) if (m.Code == e.Code) return Err(m.Status, m.Msg);
            return Err(500, fail);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Console.Error.WriteLine($"[projects] {fail}: {ex}"); return Err(500, fail); }
    }

    private static (ProjectError, int, string)[] Cat(params (ProjectError, int, string)[][] parts) => parts.SelectMany(p => p).ToArray();

    private static IResult Invalid(string what) => Err(400, what);

    private static readonly (ProjectError, int, string) Bad400Ident = (ProjectError.IdentifierTooLong, 400, "project identifier must be at most 7 characters");
    private static readonly (ProjectError, int, string) Bad400Net = (ProjectError.InvalidNetwork, 400, "network must be public or secret");

    /// <summary>Reads the shared create/update project fields (Go applied identical emoji/icon_prop rules to both).</summary>
    private static ProjectPatch ReadPatch(Body b, bool update)
    {
        var p = new ProjectPatch
        {
            Description = b.Str("description"), Timezone = b.Str("timezone"), CoverImage = b.Str("cover_image"), Emoji = b.Str("emoji"),
            GuestViewAllFeatures = b.Bool("guest_view_all_features"), Network = b.Short("network"), ModuleView = b.Bool("module_view"),
            CycleView = b.Bool("cycle_view"), IssueViewsView = b.Bool("issue_views_view"), PageView = b.Bool("page_view"),
            IntakeView = b.Bool("intake_view"), IsTimeTrackingEnabled = b.Bool("is_time_tracking_enabled"),
        };
        if (update)
        {
            p.ArchiveIn = b.Int("archive_in");
            p.CloseIn = b.Int("close_in");
            var name = b.Str("name"); if (!string.IsNullOrEmpty(name)) p.Name = name;
            var ident = b.Str("identifier"); if (!string.IsNullOrEmpty(ident)) p.Identifier = ident;
        }
        var icon = b.Obj("icon_prop");
        if (!string.IsNullOrEmpty(p.Emoji)) p.IconProp = new JsonObject();
        else if (icon is { Count: > 0 }) p.IconProp = icon;
        var lead = b.Str("project_lead_id");
        if (lead is not null)
        {
            p.LeadSet = true;
            if (lead != "") p.Lead = Guid.TryParse(lead, out var g) ? g : throw new BadBody("Invalid project_lead_id", "must be a valid UUID");
        }
        var asg = b.Str("default_assignee_id");
        if (asg is not null)
        {
            p.AssigneeSet = true;
            if (asg != "") p.Assignee = Guid.TryParse(asg, out var g) ? g : throw new BadBody("Invalid default_assignee_id", "must be a valid UUID");
        }
        return p;
    }

    private static bool HasExtras(ProjectPatch p) =>
        p.Description is not null || p.Timezone is not null || p.CoverImage is not null || p.Emoji is not null || p.IconProp is { Count: > 0 } ||
        p.LeadSet || p.AssigneeSet || p.GuestViewAllFeatures is not null || p.Network is not null || p.ModuleView is not null ||
        p.CycleView is not null || p.IssueViewsView is not null || p.PageView is not null || p.IntakeView is not null || p.IsTimeTrackingEnabled is not null;

    public void Map(RouteGroupBuilder api, IEndpointRouteBuilder root)
    {
        // ---------- projects ----------
        api.MapGet("/workspaces/{slug}/projects/", (string slug, ProjectService s, HttpContext c) => Run(async () =>
            List(await s.ListByWorkspaceAsync(slug, c.Me().Id, c.RequestAborted), p => p.ToJson()),
            "Failed to list projects", Nf("Workspace not found")));

        api.MapGet("/workspaces/{slug}/archived-projects/", (string slug, ProjectService s, HttpContext c) => Run(async () =>
            List(await s.ListArchivedAsync(slug, c.Me().Id, c.RequestAborted), p => p.ToJson()),
            "Failed to list archived projects", Nf("Workspace not found")));

        api.MapPost("/workspaces/{slug}/projects/", (string slug, ProjectService s, StateService st, HttpContext c) => Run(async () =>
        {
            var b = await Body.ReadAsync(c);
            var name = b?.Str("name");
            if (b is null || string.IsNullOrEmpty(name))
                return Results.Json(new { error = "Invalid request", detail = b is null ? "invalid JSON" : "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag" }, statusCode: 400);
            var patch = ReadPatch(b, update: false);
            if (patch.Network is { } n && n != Network.Public && n != Network.Secret) return Err(400, "network must be public or secret");
            var uid = c.Me().Id;
            var p = await s.CreateAsync(slug, name, b.Str("identifier") ?? "", uid, c.RequestAborted);
            try { await st.EnsureDefaultStatesAsync(slug, p.Id, uid, c.RequestAborted); } catch (Exception ex) when (ex is not OperationCanceledException) { /* best-effort */ }
            if (HasExtras(patch))
            {
                try { return Results.Json((await s.UpdateAsync(slug, p.Id, uid, patch, c.RequestAborted)).ToJson(), statusCode: 201); }
                catch (ProjectException e) when (e.Code == ProjectError.InvalidNetwork) { return Err(400, "network must be public or secret"); }
                catch (Exception ex) when (ex is not OperationCanceledException) { /* follow-up update failed: return the base project */ }
            }
            return Results.Json(p.ToJson(), statusCode: 201);
        }, "Failed to create project", [.. Nf("Workspace not found"), Bad400Ident]));

        api.MapGet("/workspaces/{slug}/projects/{projectId}/", (string slug, string projectId, ProjectService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : Ok((await s.GetAsync(slug, pid, c.Me().Id, c.RequestAborted)).ToJson()),
            "Failed to get project", Nf("Project not found")));

        api.MapPatch("/workspaces/{slug}/projects/{projectId}/", (string slug, string projectId, ProjectService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var b = await Body.ReadAsync(c);
            if (b is null) return Results.Json(new { error = "Invalid request body", detail = "invalid JSON" }, statusCode: 400);
            ProjectPatch patch;
            try { patch = ReadPatch(b, update: true); }
            catch (BadBody e) when (e.Message == "Invalid request") { return Results.Json(new { error = "Invalid request body", detail = e.Detail }, statusCode: 400); }
            return Ok((await s.UpdateAsync(slug, pid, c.Me().Id, patch, c.RequestAborted)).ToJson());
        }, "Failed to update project", [.. Nf("Project not found"), Bad400Ident, Bad400Net,
            (ProjectError.InvalidArchiveIn, 400, "archive_in must be zero or a positive number of months"),
            (ProjectError.InvalidCloseIn, 400, "close_in must be zero or a positive number of months")]));

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/", (string slug, string projectId, ProjectService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            await s.DeleteAsync(slug, pid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete project", Nf("Project not found")));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/archive/", (string slug, string projectId, ProjectService s, HttpContext c) => SetArchived(slug, projectId, true, s, c));
        api.MapDelete("/workspaces/{slug}/projects/{projectId}/archive/", (string slug, string projectId, ProjectService s, HttpContext c) => SetArchived(slug, projectId, false, s, c));

        // ---------- members ----------
        api.MapGet("/workspaces/{slug}/projects/{projectId}/members/", (string slug, string projectId, ProjectService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : List(await s.ListMembersAsync(slug, pid, c.Me().Id, c.RequestAborted), m => m.ToJson()),
            "Failed to list members", Nf("Project not found")));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/members/leave/", (string slug, string projectId, ProjectService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            await s.LeaveAsync(slug, pid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to leave project", Nf("Project not found")));

        api.MapGet("/workspaces/{slug}/projects/{projectId}/members/{pk}/", (string slug, string projectId, string pk, ProjectService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : !Guid.TryParse(pk, out var mid) ? Err(400, "Invalid member id")
            : Ok((await s.GetMemberAsync(slug, pid, mid, c.Me().Id, c.RequestAborted)).ToJson()),
            "Failed to get member", [.. Nf("Project not found"), (ProjectError.MemberNotFound, 404, "Member not found")]));

        api.MapPatch("/workspaces/{slug}/projects/{projectId}/members/{pk}/", (string slug, string projectId, string pk, ProjectService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(pk, out var mid)) return Err(400, "Invalid member id");
            short? role = null;
            try { role = (await Body.ReadAsync(c))?.Short("role"); } catch (BadBody) { }
            if (role is null) return Results.Json(new { error = "Invalid request", detail = "role required" }, statusCode: 400);
            return Ok((await s.UpdateMemberRoleAsync(slug, pid, mid, c.Me().Id, role.Value, c.RequestAborted)).ToJson());
        }, "Failed to update member", [.. Nf("Project not found"), (ProjectError.MemberNotFound, 404, "Member not found"), (ProjectError.InvalidRole, 400, "Invalid role")]));

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/members/{pk}/", (string slug, string projectId, string pk, ProjectService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(pk, out var mid)) return Err(400, "Invalid member id");
            await s.DeleteMemberAsync(slug, pid, mid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to remove member", [.. Nf("Project not found"), (ProjectError.MemberNotFound, 404, "Member not found")]));

        // ---------- invitations ----------
        api.MapGet("/workspaces/{slug}/projects/{projectId}/invitations/", (string slug, string projectId, ProjectService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : List(await s.ListInvitesAsync(slug, pid, c.Me().Id, c.RequestAborted), i => i.ToJson()),
            "Failed to list invitations", Nf("Project not found")));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/invitations/", (string slug, string projectId, ProjectService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var b = await Body.ReadAsync(c);
            var email = b?.Str("email");
            if (b is null || string.IsNullOrEmpty(email))
                return Results.Json(new { error = "Invalid request", detail = "Key: 'Email' Error:Field validation for 'Email' failed on the 'required' tag" }, statusCode: 400);
            var role = b.Short("role") ?? 0;
            if (role == 0) role = 10;
            var inv = await s.CreateInviteAsync(slug, pid, c.Me().Id, email, role, c.RequestAborted);
            return Results.Json(inv.ToJson(), statusCode: 201);
        }, "Failed to create invite", [.. Nf("Project not found"), (ProjectError.InvalidRole, 400, "Invalid role")]));

        api.MapGet("/workspaces/{slug}/projects/{projectId}/invitations/{pk}/", (string slug, string projectId, string pk, ProjectService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : !Guid.TryParse(pk, out var iid) ? Err(400, "Invalid invite id")
            : Ok((await s.GetInviteAsync(slug, pid, iid, c.Me().Id, c.RequestAborted)).ToJson()),
            "Failed to get invite", [.. Nf("Project not found"), (ProjectError.InviteNotFound, 404, "Invite not found")]));

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/invitations/{pk}/", (string slug, string projectId, string pk, ProjectService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(pk, out var iid)) return Err(400, "Invalid invite id");
            await s.DeleteInviteAsync(slug, pid, iid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete invite", [.. Nf("Project not found"), (ProjectError.InviteNotFound, 404, "Invite not found")]));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/invitations/{pk}/join/", (string slug, string projectId, string pk, ProjectService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : !Guid.TryParse(pk, out var iid) ? Err(400, "Invalid invite id")
            : Ok((await s.JoinByInviteIdAsync(slug, pid, iid, c.Me().Id, c.RequestAborted)).ToJson()),
            "Failed to join project", [.. Nf("Project not found"), (ProjectError.InviteNotFound, 404, "Invite not found or already accepted")]));

        api.MapPost("/workspaces/{slug}/projects/join/", (ProjectService s, HttpContext c) => Run(async () =>
        {
            var token = (await Body.ReadAsync(c))?.TryStr("token");
            if (string.IsNullOrEmpty(token))
                return Results.Json(new { error = "Invalid request", detail = "Key: 'Token' Error:Field validation for 'Token' failed on the 'required' tag" }, statusCode: 400);
            return Ok((await s.JoinByTokenAsync(token, c.Me().Id, c.RequestAborted)).ToJson());
        }, "Failed to join project", (ProjectError.InviteNotFound, 404, "Invite not found or already accepted")));

        api.MapGet("/users/me/workspaces/{slug}/projects/invitations/", (string slug, ProjectService s, HttpContext c) => Run(async () =>
            List(await s.ListUserInvitationsAsync(slug, c.Me().Id, c.RequestAborted), i => i.ToJson()),
            "Failed to list invitations", Nf("Workspace not found")));

        MapStates(api);
        MapLabels(api);
        MapFavorites(api);
    }

    private static Task<IResult> SetArchived(string slug, string projectId, bool archived, ProjectService s, HttpContext c) => Run(async () =>
    {
        if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
        await s.SetArchivedAsync(slug, pid, c.Me().Id, archived, c.RequestAborted);
        return Results.NoContent();
    }, "Failed to update project", Nf("Project not found"));

    // ---------- states ----------
    private static void MapStates(RouteGroupBuilder api)
    {
        api.MapGet("/workspaces/{slug}/projects/{projectId}/states/", (string slug, string projectId, StateService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : List(await s.ListAsync(slug, pid, c.Me().Id, c.RequestAborted), x => x.ToJson()),
            "Failed to list states", Nf("Not found")));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/states/", (string slug, string projectId, StateService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var b = await Body.ReadAsync(c);
            var name = b?.Str("name");
            if (b is null || string.IsNullOrEmpty(name))
                return Results.Json(new { error = "Invalid request", detail = "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag" }, statusCode: 400);
            var st = await s.CreateAsync(slug, pid, c.Me().Id, name, b.Str("color") ?? "", b.Str("group") ?? "", c.RequestAborted);
            return Results.Json(st.ToJson(), statusCode: 201);
        }, "Failed to create state", Nf("Not found")));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/states/reorder/", (string slug, string projectId, StateService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var raw = await Body.ReadAsync(c);
            if (raw is null) return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
            var items = new List<StateSequence>();
            foreach (var (id, seq) in ReadStatesArray(raw))
            {
                if (!Guid.TryParse(id, out var sid)) return Err(400, "Invalid state ID");
                items.Add(new StateSequence(sid, seq));
            }
            await s.ReorderAsync(slug, pid, c.Me().Id, items, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to reorder states", Nf("Not found")));

        api.MapPatch("/workspaces/{slug}/projects/{projectId}/states/{pk}/", (string slug, string projectId, string pk, StateService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(pk, out var sid)) return Err(400, "Invalid state ID");
            var b = await Body.ReadAsync(c);
            var name = b?.TryStr("name"); if (name == "") name = null;
            var color = b?.TryStr("color"); if (color == "") color = null;
            var st = await s.UpdateAsync(slug, pid, sid, c.Me().Id, name, color, b?.TryStr("group"),
                b?.Try(x => x.Dbl("sequence")), b?.Try(x => x.Bool("default")), c.RequestAborted);
            return Ok(st.ToJson());
        }, "Failed to update state", [(ProjectError.StateNotFound, 404, "State not found"), (ProjectError.Forbidden, 404, "State not found"),
            (ProjectError.InvalidStateGroup, 400, "Invalid state group")]));

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/states/{pk}/", (string slug, string projectId, string pk, StateService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(pk, out var sid)) return Err(400, "Invalid state ID");
            await s.DeleteAsync(slug, pid, sid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete state", (ProjectError.StateNotFound, 404, "State not found"), (ProjectError.Forbidden, 404, "State not found")));
    }

    private static List<(string Id, double Seq)> ReadStatesArray(Body b)
    {
        var list = new List<(string, double)>();
        if (b.Root.TryGetProperty("states", out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var it in arr.EnumerateArray())
                list.Add((it.ValueKind == JsonValueKind.Object && it.TryGetProperty("id", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString()! : "",
                          it.ValueKind == JsonValueKind.Object && it.TryGetProperty("sequence", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetDouble() : 0));
        return list;
    }

    // ---------- labels ----------
    private static void MapLabels(RouteGroupBuilder api)
    {
        api.MapGet("/workspaces/{slug}/projects/{projectId}/issue-labels/", (string slug, string projectId, LabelService s, HttpContext c) => Run(async () =>
            !Guid.TryParse(projectId, out var pid) ? Err(400, "Invalid project ID")
            : List(await s.ListByProjectAsync(slug, pid, c.Me().Id, c.RequestAborted), l => l.ToJson()),
            "Failed to list labels", Nf("Not found")));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/issue-labels/", (string slug, string projectId, LabelService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var b = await Body.ReadAsync(c);
            var name = b?.Str("name");
            if (b is null || string.IsNullOrEmpty(name))
                return Results.Json(new { error = "Invalid request", detail = "Key: 'Name' Error:Field validation for 'Name' failed on the 'required' tag" }, statusCode: 400);
            var l = await s.CreateAsync(slug, pid, c.Me().Id, name, b.Str("color") ?? "", c.RequestAborted);
            return Results.Json(l.ToJson(), statusCode: 201);
        }, "Failed to create label", Nf("Not found")));

        api.MapPatch("/workspaces/{slug}/projects/{projectId}/issue-labels/{pk}/", (string slug, string projectId, string pk, LabelService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(pk, out var lid)) return Err(400, "Invalid label ID");
            var b = await Body.ReadAsync(c);
            var name = b?.TryStr("name"); if (name == "") name = null;
            var color = b?.TryStr("color"); if (color == "") color = null;
            return Ok((await s.UpdateAsync(slug, pid, lid, c.Me().Id, name, color, c.RequestAborted)).ToJson());
        }, "Failed to update label", (ProjectError.LabelNotFound, 404, "Label not found"), (ProjectError.Forbidden, 404, "Label not found")));

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/issue-labels/{pk}/", (string slug, string projectId, string pk, LabelService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            if (!Guid.TryParse(pk, out var lid)) return Err(400, "Invalid label ID");
            await s.DeleteAsync(slug, pid, lid, c.Me().Id, c.RequestAborted);
            return Results.NoContent();
        }, "Failed to delete label", (ProjectError.LabelNotFound, 404, "Label not found"), (ProjectError.Forbidden, 404, "Label not found")));
    }

    // ---------- favorites ----------
    private static (ProjectError, int, string)[] FavMap => [
        (ProjectError.FavWorkspace, 404, "Not found"), (ProjectError.FavForbidden, 404, "Not found"), (ProjectError.FavNotFound, 404, "Not found"),
        (ProjectError.FavBadEntity, 400, "unsupported favorite entity type"), (ProjectError.FavBadParent, 400, "parent must be one of your folders"),
        (ProjectError.FavBadName, 400, "name is required")];

    private static void MapFavorites(RouteGroupBuilder api)
    {
        api.MapGet("/users/me/favorite-projects/", (FavoriteStore f, HttpContext c) => Run(async () =>
            Results.Ok(new { project_ids = (await f.ListProjectIdsByUserAsync(c.Me().Id, c.RequestAborted)).Select(g => g.ToString()).ToList() }),
            "Failed to load favorites"));

        api.MapPost("/workspaces/{slug}/projects/{projectId}/favorite", (string slug, string projectId, ProjectService s, FavoriteStore f, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            var p = await s.GetAsync(slug, pid, c.Me().Id, c.RequestAborted);
            await f.AddProjectAsync(c.Me().Id, p.WorkspaceId, pid, c.RequestAborted);
            return Results.Ok(new { project_id = pid.ToString() });
        }, "Failed to add favorite", Nf("Project not found")));

        api.MapDelete("/workspaces/{slug}/projects/{projectId}/favorite", (string slug, string projectId, ProjectService s, FavoriteStore f, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(projectId, out var pid)) return Err(400, "Invalid project ID");
            await s.GetAsync(slug, pid, c.Me().Id, c.RequestAborted);
            await f.RemoveProjectAsync(c.Me().Id, pid, c.RequestAborted);
            return Results.Ok(new { message = "ok" });
        }, "Failed to remove favorite", Nf("Project not found")));

        api.MapGet("/workspaces/{slug}/favorites/", (string slug, FavoriteService s, HttpContext c) => Run(async () =>
            List(await s.ListAsync(slug, c.Me().Id, c.RequestAborted), x => x.ToJson()), "Favorites request failed", FavMap));

        api.MapPost("/workspaces/{slug}/favorites/", (string slug, FavoriteService s, HttpContext c) => Run(async () =>
        {
            var b = await Body.ReadAsync(c);
            if (b is null) return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
            var uid = c.Me().Id;
            if (b.Bool("is_folder") == true)
                return Results.Json((await s.CreateFolderAsync(slug, uid, b.Str("name") ?? "", c.RequestAborted)).ToJson(), statusCode: 201);
            if (!Guid.TryParse(b.Str("entity_id"), out var eid)) return Err(400, "Invalid entity_id");
            if (!Guid.TryParse(b.Str("project_id"), out var pid)) return Err(400, "Invalid project_id");
            var fav = await s.AddEntityAsync(slug, uid, b.Str("entity_type") ?? "", eid, pid, b.Str("name") ?? "", c.RequestAborted);
            return Results.Json(fav.ToJson(), statusCode: 201);
        }, "Favorites request failed", FavMap));

        api.MapPatch("/workspaces/{slug}/favorites/{favId}/", (string slug, string favId, FavoriteService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(favId, out var id)) return Err(400, "Invalid favorite ID");
            var b = await Body.ReadAsync(c);
            if (b is null) return Results.Json(new { error = "Invalid request", detail = "invalid JSON" }, statusCode: 400);
            var parent = b.Str("parent_id");
            Guid? parentId = null;
            if (!string.IsNullOrEmpty(parent)) parentId = Guid.TryParse(parent, out var g) ? g : null;
            if (!string.IsNullOrEmpty(parent) && parentId is null) return Err(400, "Invalid parent_id");
            var fav = await s.UpdateAsync(slug, c.Me().Id, id, b.Str("name"), parent is not null, parentId, b.Dbl("sort_order"), c.RequestAborted);
            return Ok(fav.ToJson());
        }, "Favorites request failed", FavMap));

        api.MapDelete("/workspaces/{slug}/favorites/{favId}/", (string slug, string favId, FavoriteService s, HttpContext c) => Run(async () =>
        {
            if (!Guid.TryParse(favId, out var id)) return Err(400, "Invalid favorite ID");
            await s.DeleteAsync(slug, c.Me().Id, id, c.RequestAborted);
            return Results.NoContent();
        }, "Favorites request failed", FavMap));
    }
}
